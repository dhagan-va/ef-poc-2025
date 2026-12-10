using EdiConsole.Tests.Support;
using EdiFabric.Core.Model.Edi;
using EdiFabric.Templates.Hipaa5010;

namespace EdiConsole.Tests.InterestingThingsAboutEdiFabric;

/// <summary>
/// Interesting things about EdiFabric: its own <c>IsValid</c> can throw instead of reporting errors. When a claim (2300)
/// is left with no service lines (2400), <c>IsValid</c> at SNIP 3 or 4 throws a NullReferenceException from the
/// template's <c>Loop_2300_837P.ValidateEdi</c>; at SNIP 1 and 2 it returns the errors. Each test damages claim 1000A
/// of 837p-sample.edi and reads it: 1 EdiFabric operation per test (<c>IsValid</c> costs none). Run only this family
/// with: dotnet test --filter "FullyQualifiedName~InterestingThingsAboutEdiFabric".
/// </summary>
public sealed class IsValidThrowsTests
{
    [Fact]
    public void Throws_when_a_claim_loses_its_LX()
    {
        // With no LX to open a service line, the reader drops SV1 and DTP: claim 1000A has no lines at all.
        var transaction = EditedSample.Read(
            before: "CLM*1000A*140***19:B:1*Y*A*Y*Y~HI*ABK:I10~LX*1~SV1*",
            after: "CLM*1000A*140***19:B:1*Y*A*Y*Y~HI*ABK:I10~SV1*");

        Assert.Null(Claim1000A(transaction).Loop2400);
        Assert.False(transaction.IsValid(out _, At(ValidationLevel.SyntaxOnly_SNIP1)));      // SNIP 1 and 2 report it
        Assert.False(transaction.IsValid(out _, At(ValidationLevel.LimitsAndCodes_SNIP2)));
        AssertThrowsInTheClaimLoop(transaction, ValidationLevel.Balancing_SNIP3);             // SNIP 3 and 4 throw
        AssertThrowsInTheClaimLoop(transaction, ValidationLevel.InterSegment_SNIP4);
    }

    [Fact]
    public void Throws_when_a_stray_HL_follows_a_CLM()
    {
        // The HL opens a new subscriber, where HI, LX, SV1 and DTP don't fit, so the reader drops them:
        // claim 1000A is left with no lines at all.
        var transaction = EditedSample.Read(
            before: "CLM*1000A*140***19:B:1*Y*A*Y*Y~HI*",
            after: "CLM*1000A*140***19:B:1*Y*A*Y*Y~HL*9*1*22*0~HI*");

        Assert.Null(Claim1000A(transaction).Loop2400);
        Assert.False(transaction.IsValid(out _, At(ValidationLevel.SyntaxOnly_SNIP1)));      // SNIP 1 and 2 report it
        Assert.False(transaction.IsValid(out _, At(ValidationLevel.LimitsAndCodes_SNIP2)));
        AssertThrowsInTheClaimLoop(transaction, ValidationLevel.Balancing_SNIP3);             // SNIP 3 and 4 throw
        AssertThrowsInTheClaimLoop(transaction, ValidationLevel.InterSegment_SNIP4);
    }

    // ── Helpers ─────────────────────────────────────────────────────────────────────────────────────────────

    private static Loop_2300_837P Claim1000A(TS837P transaction)
    {
        var claim = transaction.Loop2000A[0].Loop2000B[0].Loop2300[0];
        Assert.Equal("1000A", claim.CLM_ClaimInformation.PatientControlNumber_01);     // CLM01
        return claim;
    }

    /// <summary>The exception comes from EdiFabric's own check of the claim loop, not from anything of ours.</summary>
    private static void AssertThrowsInTheClaimLoop(TS837P transaction, ValidationLevel level)
    {
        var exception = Assert.Throws<NullReferenceException>(() => transaction.IsValid(out _, At(level)));
        Assert.Equal(
            $"{nameof(Loop_2300_837P)}.{nameof(Loop_2300_837P.ValidateEdi)}",
            $"{exception.TargetSite?.DeclaringType?.Name}.{exception.TargetSite?.Name}");
    }

    private static ValidationSettings At(ValidationLevel level) => new() { ValidationLevel = level };
}
