using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Amazon.S3;
using EdiConsole.Domain.Tracking;
using EdiConsole.Ingestion;
using EdiConsole.Persistence;
using EdiConsole.Sourcing;
using EdiConsole.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EdiConsole.Tests.EndToEnd;

/// <summary>
/// The whole path, from an S3 bucket to the database: the app's own services, configured for a throwaway moto bucket
/// and a throwaway database, run the same steps as Program.cs. Needs moto on port 5001, SQL Server Express and the
/// EdiFabric key. Costs 2 EdiFabric operations a run (a duplicate costs none). Run only these with:
/// dotnet test --filter "Category=EndToEnd".
/// </summary>
[Trait("Category", "EndToEnd")]
public sealed class S3ToDatabaseTests
{
    private const string Prefix = "incoming/";

    [Fact]
    public async Task Each_file_goes_from_the_bucket_into_the_database_once()
    {
        TestLicense.EnsureSet();
        await using var bucket = await MotoBucket.CreateAsync();       // first, so a stopped moto fails before a database is made
        await using var database = await TestDatabase.CreateAsync();
        var valid = Sample("837-sample-file.edi");
        await bucket.PutAsync(Prefix + "837-sample-file.edi", valid);                    // a valid 837P with 2 claims
        await bucket.PutAsync(Prefix + "837p-sample.edi", Sample("837p-sample.edi"));    // the same bytes, under another name
        await bucket.PutAsync(Prefix + "837-sample-file-unexpected-segment.edi",
            Sample("837-sample-file-unexpected-segment.edi"));                           // 3 validation issues

        var firstRun = await RunTheAppAsync(bucket, database);

        // One line per file, in name order. The second copy of the bytes is caught in the same run, before parsing.
        Assert.Equal(
            [
                "837-sample-file-unexpected-segment.edi Rejected 3 issue(s)",
                "837-sample-file.edi Accepted 2 claim(s)",
                "837p-sample.edi Duplicate already ingested: skipped",
            ],
            FileLines(firstRun));
        Assert.Contains("Done: 1 accepted, 1 rejected, 1 duplicate(s), 0 failed.", firstRun);

        // Saved: the rejected file with its issues and no claims, the accepted one with its claims. The duplicate isn't.
        await using (var db = database.CreateContext())
        {
            var files = await db.IngestedFiles.Include(f => f.Claims).Include(f => f.Issues).OrderBy(f => f.Id).ToListAsync();
            Assert.Collection(
                files,
                rejected =>
                {
                    Assert.Equal("837-sample-file-unexpected-segment.edi", rejected.FileName);
                    Assert.Equal(IngestionStatus.Rejected, rejected.Status);
                    Assert.Equal(3, rejected.ErrorCount);
                    Assert.Equal(3, rejected.Issues.Count);
                    Assert.Empty(rejected.Claims);
                },
                accepted =>
                {
                    Assert.Equal("837-sample-file.edi", accepted.FileName);                            // the key without the prefix
                    Assert.Equal(IngestionStatus.Accepted, accepted.Status);
                    Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(valid)), accepted.Sha256);   // the uploaded bytes, exactly
                    Assert.Equal(2, accepted.ClaimCount);
                    Assert.Equal(["1000A", "1001A"], accepted.Claims.Select(c => c.PatientControlNumber).Order());
                    Assert.Empty(accepted.Issues);
                });
        }

        var secondRun = await RunTheAppAsync(bucket, database);

        // Every file was seen before: nothing is parsed or saved.
        Assert.Equal(
            [
                "837-sample-file-unexpected-segment.edi Duplicate already ingested: skipped",
                "837-sample-file.edi Duplicate already ingested: skipped",
                "837p-sample.edi Duplicate already ingested: skipped",
            ],
            FileLines(secondRun));
        await using (var db = database.CreateContext())
        {
            Assert.Equal(2, await db.IngestedFiles.CountAsync());
        }
    }

    /// <summary>
    /// What Program.cs does, without the host: the app's services built from its settings, the two startup checks, then
    /// the run. New services each time, as each start of the app gets. Returns the run report.
    /// </summary>
    private static async Task<string> RunTheAppAsync(MotoBucket bucket, TestDatabase database)
    {
        var settings = new Dictionary<string, string?>
        {
            ["FileSource:Kind"] = "S3",
            ["S3Source:BucketName"] = bucket.Name,
            ["S3Source:Prefix"] = Prefix,
            ["S3Source:ServiceUrl"] = MotoBucket.Endpoint,
            ["S3Source:Region"] = "us-east-1",
            ["ConnectionStrings:EdiDb"] = database.ConnectionString,
        };
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);   // the host registers it in the app: the options bind from it
        services.AddLogging();                                   // no logging provider: the test reads the run report
        services.AddIngestion(configuration);
        services.AddSingleton<IAmazonS3>(bucket.Client);         // replaces the app's client, whose credentials depend on the machine

        await using var app = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        var output = new StringWriter();

        Assert.True(await app.GetRequiredService<DatabaseCheck>().PassesAsync(output), output.ToString());
        Assert.True(await app.GetRequiredService<IFileSourceCheck>().PassesAsync(output), output.ToString());
        await app.GetRequiredService<FolderIngestion>().RunAsync(output);

        return output.ToString();
    }

    /// <summary>The report's file lines (the ones indented by two spaces), with the column padding collapsed.</summary>
    private static string[] FileLines(string report) =>
        report.Split(Environment.NewLine)
            .Where(line => line.StartsWith("  ", StringComparison.Ordinal))
            .Select(line => Regex.Replace(line.Trim(), @"\s+", " "))
            .ToArray();

    private static byte[] Sample(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "samples", name));
}
