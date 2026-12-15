using EdiConsole.Validation.CodeSets;

namespace EdiConsole.Tests.Validation.CodeSets;

/// <summary>How a code list file is read, and the lists the app ships (src/EdiConsole/CodeSets).</summary>
public sealed class CodeSetFileTests
{
    [Fact]
    public void Each_line_gives_its_first_word_and_comments_and_blank_lines_are_skipped()
    {
        string[] lines =
        [
            "# Place of service",
            "",
            "11  Office",
            "   ",
            "\t19\tOff Campus-Outpatient Hospital",
            "  # an indented comment",
            "A1",
        ];

        Assert.Equal(["11", "19", "A1"], CodeSetFile.Parse(lines).Order());
    }

    [Fact]
    public void Codes_are_compared_as_written()
    {
        var codes = CodeSetFile.Parse(["AB1 a code with letters"]);

        Assert.Equal((true, false), (codes.Contains("AB1"), codes.Contains("ab1")));
    }

    // The list holds only the codes the samples use, each checked against CMS's Place of Service Code Set.
    [Fact]
    public void The_shipped_place_of_service_list_holds_the_samples_codes()
    {
        var codeSets = new FileCodeSets(Path.Combine(AppContext.BaseDirectory, FileCodeSets.FolderName));

        Assert.Equal(["11", "19"], codeSets.PlacesOfService.Order());
    }

    // The samples' codes that each source has: the ICD-10-CM files have neither J0290 nor R0510, which one sample
    // sends.
    [Fact]
    public void The_shipped_diagnosis_and_procedure_lists_hold_the_samples_codes_their_sources_have()
    {
        var codeSets = new FileCodeSets(Path.Combine(AppContext.BaseDirectory, FileCodeSets.FolderName));

        Assert.Equal(["I10"], codeSets.Diagnoses.Order());
        Assert.Equal(["86663", "87070", "99213", "99214"], codeSets.Procedures.Order());
    }
}
