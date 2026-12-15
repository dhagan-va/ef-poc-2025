using EdiConsole.Ingestion;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace EdiConsole.Tests.Ingestion;

/// <summary>
/// The settings AddIngestion checks when the ingestion options are first needed. No database is opened.
/// </summary>
public sealed class IngestionServiceExtensionsTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(5)]     // above EdiFabric's 4: our SNIP 5 rules
    [InlineData(7)]
    public void A_SnipLevel_from_1_to_7_is_accepted(byte level)
    {
        using var provider = Build(level);

        Assert.Equal(level, provider.GetRequiredService<IOptions<IngestionOptions>>().Value.SnipLevel);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    public void A_SnipLevel_outside_1_to_7_names_the_setting(byte level)
    {
        using var provider = Build(level);

        var ex = Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<IngestionOptions>>().Value);
        Assert.Contains("Ingestion:SnipLevel", ex.Message);
    }

    private static ServiceProvider Build(byte snipLevel)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Ingestion:SnipLevel"] = snipLevel.ToString(),
            ["ConnectionStrings:EdiDb"] = "Server=nowhere;Database=none",   // AddIngestion needs one; never opened
        }).Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging();
        services.AddIngestion(configuration);
        return services.BuildServiceProvider();
    }
}
