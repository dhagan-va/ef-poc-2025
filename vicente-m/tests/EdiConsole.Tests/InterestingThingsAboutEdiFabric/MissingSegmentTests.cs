using EdiConsole.Tests.Support;
using EdiFabric.Core.ErrorCodes;
using EdiFabric.Core.Model.Edi;

namespace EdiConsole.Tests.InterestingThingsAboutEdiFabric;

/// <summary>
/// Interesting things about EdiFabric: how <c>IsValid</c> reports a missing required segment. At SNIP 1 it doesn't:
/// the file is valid. From SNIP 2 it reports one error per missing segment, naming the segment, its loop and its
/// position, but not the claim. Our rules count on both facts: a rule returns no issues when a required segment it
/// reads is missing, because <c>IsValid</c> has reported it (docs/Phase 3 Plan.md, "Decided"). Each test reads an
/// edited 837p-sample.edi: 1 EdiFabric operation per test.
/// </summary>
public sealed class MissingSegmentTests
{
    [Fact]
    public void Reports_a_missing_segment_only_from_SNIP_2()
    {
        // Claim 1000A without its HI, a segment every claim requires.
        var transaction = EditedSample.Read(
            before: "CLM*1000A*140***19:B:1*Y*A*Y*Y~HI*ABK:I10~",
            after: "CLM*1000A*140***19:B:1*Y*A*Y*Y~");

        Assert.True(transaction.IsValid(out _, At(ValidationLevel.SyntaxOnly_SNIP1)));      // SNIP 1: "valid"

        ValidationLevel[] fromSnip2 =
            [ValidationLevel.LimitsAndCodes_SNIP2, ValidationLevel.Balancing_SNIP3, ValidationLevel.InterSegment_SNIP4];
        foreach (var level in fromSnip2)
        {
            Assert.False(transaction.IsValid(out var result, At(level)));
            var error = Assert.Single(result.Errors);
            Assert.Equal(("HI", "2300"), (error.Name, error.LoopId));                       // the segment and its loop
            Assert.Equal(SegmentErrorCode.RequiredSegmentMissing, Assert.Single(error.Codes));
        }
    }

    [Fact]
    public void Reports_one_error_for_each_claim_missing_its_HI()
    {
        // Both claims without their HI. Each error names the loop (2300) and a position, never the claim.
        var transaction = EditedSample.Read(before: "~HI*ABK:I10~", after: "~");

        Assert.False(transaction.IsValid(out var result, At(ValidationLevel.InterSegment_SNIP4)));
        Assert.Equal(
            [("HI", "2300", 22), ("HI", "2300", 36)],
            result.Errors.Select(error => (error.Name, error.LoopId, error.Position)));
        Assert.All(result.Errors,
            error => Assert.Equal(SegmentErrorCode.RequiredSegmentMissing, Assert.Single(error.Codes)));
    }

    private static ValidationSettings At(ValidationLevel level) => new() { ValidationLevel = level };
}
