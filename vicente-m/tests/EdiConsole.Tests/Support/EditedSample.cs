using System.Text;
using EdiFabric.Framework.Readers;
using EdiFabric.Templates.Hipaa5010;

namespace EdiConsole.Tests.Support;

/// <summary>
/// Reads 837p-sample.edi after a text edit, to see how EdiFabric handles a damaged file. Each read costs 1 EdiFabric
/// operation.
/// </summary>
internal static class EditedSample
{
    /// <summary>
    /// Reads 837p-sample.edi with every occurrence of <paramref name="before"/> replaced by <paramref name="after"/>.
    /// SE01 is recounted, so the edit is the file's only error.
    /// </summary>
    public static TS837P Read(string before, string after)
    {
        TestLicense.EnsureSet();

        // The sample has one segment per line. Joined without line breaks, an edit can span several segments.
        var path = Path.Combine(AppContext.BaseDirectory, "samples", "837p-sample.edi");
        var text = string.Join("~", File.ReadAllText(path).Split('~').Select(segment => segment.Trim()));
        if (!text.Contains(before))
            throw new ArgumentException($"\"{before}\" isn't in 837p-sample.edi.", nameof(before));
        var segments = text.Replace(before, after).Split('~', StringSplitOptions.RemoveEmptyEntries).ToList();

        // SE01 is the number of segments from ST to SE.
        int st = segments.FindIndex(s => s.StartsWith("ST*")), se = segments.FindIndex(s => s.StartsWith("SE*"));
        segments[se] = $"SE*{se - st + 1}*{segments[se].Split('*')[2]}";

        using var stream = new MemoryStream(Encoding.ASCII.GetBytes(string.Join("~", segments) + "~"));
        using var reader = new X12Reader(stream, "EdiFabric.Templates.Hipaa", new X12ReaderSettings());
        return reader.ReadToEnd().OfType<TS837P>().Single();
    }
}
