using System.Text;
using EdiConsole.Tests.Support;
using EdiFabric.Core.ErrorCodes;
using EdiFabric.Core.Model.Edi.ErrorContexts;
using EdiFabric.Core.Model.Edi.X12;
using EdiFabric.Framework.Readers;

namespace EdiConsole.Tests.InterestingThingsAboutEdiFabric;

/// <summary>
/// Interesting things about EdiFabric: its reader stops at its first error. It returns the error and then nothing more,
/// even when the error is about one transaction set and the file's GE and IEA follow it. So a trailer the reader didn't
/// return may still be in the file, and our parser says whether the read reached the end
/// (<see cref="EdiConsole.Parsing.ParsedFile.ReadToEnd"/>). Each test reads one file: 1 EdiFabric operation per test.
/// </summary>
public sealed class ReaderStopsTests
{
    [Fact]
    public void Returns_one_error_about_the_file_for_a_file_that_isnt_X12()
    {
        var items = Read(Encoding.ASCII.GetBytes("ClaimId,Amount\r\n1000A,140\r\n"));    // a CSV

        var error = Assert.IsType<ReaderErrorContext>(Assert.Single(items));
        Assert.Equal(ReaderErrorCode.ImproperEndOfFile, error.ReaderErrorCode);
        Assert.Null(error.MessageErrorContext);                                        // about no transaction set
    }

    [Fact]
    public void Stops_at_a_transaction_set_it_has_no_template_for()
    {
        // ISA, GS, ST…SE (a 275), GE, IEA. The templates have no 275.
        var items = Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "samples", "sample_275_with_attachment.edi")));

        Assert.Collection(
            items,
            item => Assert.IsType<ISA>(item),
            item => Assert.IsType<GS>(item),
            item =>
            {
                var error = Assert.IsType<ReaderErrorContext>(item);
                Assert.Equal(ReaderErrorCode.InvalidSpecOrAssembly, error.ReaderErrorCode);
                Assert.Equal("0001", error.MessageErrorContext?.ControlNumber);       // about the 275's transaction set
            });                                                                         // and then nothing: no GE, no IEA
    }

    private static List<object> Read(byte[] content)
    {
        TestLicense.EnsureSet();
        using var reader = new X12Reader(new MemoryStream(content), "EdiFabric.Templates.Hipaa", new X12ReaderSettings());
        return reader.ReadToEnd().Cast<object>().ToList();
    }
}
