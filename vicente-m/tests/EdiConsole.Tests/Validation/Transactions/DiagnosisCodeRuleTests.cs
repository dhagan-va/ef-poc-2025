using EdiConsole.Domain.Tracking;
using EdiConsole.Tests.Support;
using EdiConsole.Validation.Transactions;
using EdiFabric.Core.ErrorCodes;
using EdiFabric.Core.Model.Edi.X12;
using EdiFabric.Templates.Hipaa5010;

namespace EdiConsole.Tests.Validation.Transactions;

/// <summary>
/// The ICD-10-CM diagnosis rule (SNIP 5), on <see cref="InMemory837P.TwoSubscribers"/>: claim A gets an HI. No
/// EdiFabric operation is spent.
/// </summary>
/// <remarks>
/// Each condition in the rule's <c>Check</c> names the test here that backs it, which has a row for each case the
/// condition's comment lists. Those tests run the validator as the app registers it, with the list the app ships (I10),
/// and keep the rows about claim A's HI and one of its elements, so a row shows who reports its case, <c>IsValid</c> or
/// the rule, and that the case is reported once. The rest check the level, the gate and what the rule reports: its
/// location and message.
/// </remarks>
public sealed class DiagnosisCodeRuleTests
{
    private const string Ours = TransactionCodes.UnknownDiagnosisCode;
    private const string Thirty = "ABCDEFGHIJABCDEFGHIJABCDEFGHIJ";        // the longest IsValid accepts
    private const string ThirtyOne = Thirty + "A";                         // one over

    private readonly DiagnosisCodeRule _rule = new(ListedCodes.WithDiagnoses("I10"));

    [Fact]
    public void A_diagnosis_off_the_list_is_reported_on_its_component()
    {
        var scope = ScopeOf(Tree(2, "ABF", "J0290"));
        var hi = scope.Loop.AllHI.HI_HealthCareDiagnosisCode;

        var issue = Assert.Single(_rule.Check(scope));

        Assert.Equal(("0001", "A", Ours), (issue.TransactionSetControlNumber, issue.PatientControlNumber, issue.Code));
        Assert.Equal(("HI", scope.Transaction.Segments[hi].Position, "2300", 2), (issue.Segment, issue.SegmentPosition, issue.LoopId, issue.ElementPosition));
        Assert.Equal("HI02-2: J0290 isn't on the ICD-10-CM code list.", issue.Message);
    }

    [Fact]
    public void The_rule_judges_against_the_list_it_is_given()
    {
        var rule = new DiagnosisCodeRule(ListedCodes.WithDiagnoses("J0290"));

        Assert.Empty(rule.Check(ScopeOf(Tree(1, "ABK", "J0290"))));
        Assert.Single(rule.Check(ScopeOf(Tree(1, "ABK", "I10"))));
    }

    // Backs the rule's first guard: the claim has its diagnoses (2300 HI).
    [Fact]
    public void A_claim_without_diagnoses_is_reported_once_by_IsValid()
    {
        var tree = Tree(1, "ABK", "J0290");
        ClaimOf(tree).AllHI = null;
        var position = new SegmentIndex(tree)[ClaimOf(tree).CLM_ClaimInformation].Position + 1;     // right after its CLM

        var issues = AtSnip5(tree);

        Assert.Equal(["HI " + nameof(SegmentErrorCode.RequiredSegmentMissing)], AppValidation.About(issues, "HI", position, element: 1));
        Assert.DoesNotContain(issues, issue => issue.Code == Ours);
    }

    // Backs the guard on each code: it's ICD-10-CM (ABK in HI01, ABF in HI02 to HI12). HI01 is I10 unless the row sets it.
    [Theory]
    [InlineData(1, "BK", "0340", null)]                                                            // ICD-9-CM: not judged
    [InlineData(2, "BF", "V7389", null)]
    [InlineData(1, "XX", "J0290", "HI01-1 " + nameof(DataElementErrorCode.InvalidCodeValue))]
    [InlineData(1, "ABF", "J0290", "HI01-1 " + nameof(DataElementErrorCode.InvalidCodeValue))]     // ABF in HI01
    [InlineData(2, "ABK", "J0290", "HI02-1 " + nameof(DataElementErrorCode.InvalidCodeValue))]     // ABK after HI01
    [InlineData(2, null, null, null)]                                                              // an empty position
    public void Only_ICD_10_CM_codes_are_judged(int element, string? qualifier, string? code, string? expected)
    {
        var tree = Tree(element, qualifier, code);

        Assert.Equal(expected is null ? [] : new[] { expected }, AboutHi(AtSnip5(tree), tree, element));
    }

    // Backs the rule's finding. HI01 is I10 unless the row sets it.
    [Theory]
    [InlineData(1, "ABK", "I10", null)]                                                            // on the list
    [InlineData(2, "ABF", "I10", null)]
    [InlineData(1, "ABK", "J0290", "HI01-2 " + Ours)]
    [InlineData(2, "ABF", "R0510", "HI02-2 " + Ours)]
    [InlineData(12, "ABF", "J029", "HI12-2 " + Ours)]                                              // the last an HI holds
    [InlineData(1, "ABK", "i10", "HI01-2 " + Ours)]                                                // compared as written
    [InlineData(2, "ABF", Thirty, "HI02-2 " + Ours)]
    [InlineData(1, "ABK", null, "HI01-2 " + nameof(DataElementErrorCode.RequiredDataElementMissing))]
    [InlineData(2, "ABF", ThirtyOne, "HI02-2 " + nameof(DataElementErrorCode.DataElementTooLong))]
    public void Each_diagnosis_off_the_list_is_reported_once(int element, string qualifier, string? code, string? expected)
    {
        var tree = Tree(element, qualifier, code);

        Assert.Equal(expected is null ? [] : new[] { expected }, AboutHi(AtSnip5(tree), tree, element));
    }

    [Fact]
    public void Below_SNIP_5_the_rule_doesnt_run()
    {
        var issues = AppValidation.TransactionValidator().Validate(Tree(1, "ABK", "J0290"), new ISA(), new GS(), snipLevel: 4);

        Assert.DoesNotContain(issues, issue => issue.Code == Ours);
    }

    // A loop over its maximum is a structural error, which closes the gate; this rule checks one value against a list,
    // so it still runs.
    [Fact]
    public void A_structural_error_doesnt_stop_the_rule()
    {
        var tree = Tree(1, "ABK", "J0290");
        ClaimOf(tree).Loop2400 = InMemory837P.Claim("A", Enumerable.Repeat("1", 51).ToArray()).Loop2400;   // one over 50

        var issues = AtSnip5(tree);

        Assert.Contains(issues, issue => issue.Code == nameof(SegmentErrorCode.LoopExceedsMaximumUse));
        Assert.Equal(["HI01-2 " + Ours], AboutHi(issues, tree, element: 1));
    }

    private static IReadOnlyList<ValidationIssue> AtSnip5(TS837P tree) =>
        AppValidation.TransactionValidator().Validate(tree, new ISA(), new GS(), snipLevel: 5);

    // The rows about claim A's HI and one of its elements, such as "HI02-2 UnknownDiagnosisCode".
    private static string[] AboutHi(IEnumerable<ValidationIssue> issues, TS837P tree, int element) =>
        AppValidation.About(issues, "HI", new SegmentIndex(tree)[ClaimOf(tree).AllHI.HI_HealthCareDiagnosisCode].Position, element);

    // TwoSubscribers, whose claim A gets an HI: HI01 is I10 (ABK), and the given element gets this qualifier and code.
    // A null qualifier and code leave that element out.
    private static TS837P Tree(int element, string? qualifier, string? code)
    {
        var tree = InMemory837P.TwoSubscribers();
        C022_HealthCareCodeInformation_4? diagnosis = qualifier is null && code is null
            ? null
            : new() { CodeListQualifierCode_01 = qualifier, IndustryCode_02 = code };
        ClaimOf(tree).AllHI = new()
        {
            HI_HealthCareDiagnosisCode = new()
            {
                HealthCareCodeInformation_01 = element == 1
                    ? new() { CodeListQualifierCode_01 = qualifier, IndustryCode_02 = code }
                    : new() { CodeListQualifierCode_01 = "ABK", IndustryCode_02 = "I10" },
                HealthCareCodeInformation_02 = element == 2 ? diagnosis : null,
                HealthCareCodeInformation_12 = element == 12 ? diagnosis : null,
            },
        };
        return tree;
    }

    // Claim A, as the walk gives it.
    private static ClaimScope ScopeOf(TS837P tree)
    {
        var transaction = new TransactionScope(tree, new ISA(), new GS(), new HashSet<string>(), new SegmentIndex(tree));
        var loop2000A = tree.Loop2000A[0];
        var subscriber = new SubscriberScope(new BillingProviderScope(transaction, loop2000A), loop2000A.Loop2000B[0]);
        return new ClaimScope(subscriber, Patient: null, ClaimOf(tree));
    }

    private static Loop_2300_837P ClaimOf(TS837P tree) => tree.Loop2000A[0].Loop2000B[0].Loop2300[0];
}
