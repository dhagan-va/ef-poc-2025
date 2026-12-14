using EdiConsole.Domain.Tracking;
using EdiConsole.Tests.Support;
using EdiConsole.Validation.Transactions;
using EdiFabric.Core.ErrorCodes;
using EdiFabric.Core.Model.Edi.X12;
using EdiFabric.Templates.Hipaa5010;

namespace EdiConsole.Tests.Validation.Transactions;

/// <summary>
/// The SV107 pointer rule (SNIP 4), on <see cref="InMemory837P.TwoSubscribers"/>: claim A gets an HI with two diagnoses
/// (J020, R509), and its first line an SV107 that points to the first. No EdiFabric operation is spent.
/// </summary>
/// <remarks>
/// Each condition in the rule's <c>Check</c> names the test here that backs it, which has a row for each case the
/// condition's comment lists. Those tests run the validator as the app registers it and keep the rows about that line's
/// SV1, or claim A's HI, so a row shows who reports its case, <c>IsValid</c> or the rule, and that the case is reported
/// once. The rest check what the rule reports: its location and message.
/// </remarks>
public sealed class DiagnosisPointerRuleTests
{
    private const string Twelve = "D01,D02,D03,D04,D05,D06,D07,D08,D09,D10,D11,D12";        // as many as an HI holds

    private readonly DiagnosisPointerRule _rule = new();

    [Fact]
    public void A_line_pointing_to_its_claims_diagnoses_passes()
    {
        Assert.Empty(_rule.Check(ScopeOf(Tree(p1: "2", p2: "1"))));
    }

    [Fact]
    public void A_pointer_to_a_diagnosis_the_claim_doesnt_have_is_reported_on_its_component()
    {
        var scope = ScopeOf(Tree(p1: "1", p2: "3"));
        var sv1 = scope.Loop.SV1_ProfessionalService;

        var issue = Assert.Single(_rule.Check(scope));

        Assert.Equal(("0001", "A", TransactionCodes.InvalidDiagnosisPointer), (issue.TransactionSetControlNumber, issue.PatientControlNumber, issue.Code));
        Assert.Equal(("SV1", scope.Transaction.Segments[sv1].Position, "2400", 7), (issue.Segment, issue.SegmentPosition, issue.LoopId, issue.ElementPosition));
        Assert.Equal("SV107-2: points to diagnosis 3, which the claim doesn't have.", issue.Message);
    }

    // Backs the rule's first condition: the line has its pointers (SV1, with SV107).
    [Theory]
    [InlineData(false, true, "SV1 " + nameof(SegmentErrorCode.RequiredSegmentMissing))]           // no SV1
    [InlineData(true, false, "SV107 " + nameof(DataElementErrorCode.RequiredDataElementMissing))]   // no SV107
    public void A_line_without_its_pointers_is_reported_once_by_IsValid(bool withSv1, bool withSv107, string expected)
    {
        var tree = Tree(sv107: withSv107);
        var position = new SegmentIndex(tree)[LineOf(tree).SV1_ProfessionalService].Position;
        if (!withSv1)
            LineOf(tree).SV1_ProfessionalService = null;

        var issues = AppValidation.TransactionValidator().Validate(tree, new ISA(), new GS(), snipLevel: 4);

        Assert.Equal([expected], AboutThePointers(issues, position));
        Assert.DoesNotContain(issues, issue => issue.Code == TransactionCodes.InvalidDiagnosisPointer);
    }

    // Backs the rule's second condition, for an HI that IsValid reported missing. Claim A's line points to both
    // diagnoses it would have.
    [Fact]
    public void A_claim_without_diagnoses_is_reported_once_by_IsValid()
    {
        var tree = Tree(p1: "1", p2: "2", hi: false);
        var position = new SegmentIndex(tree)[ClaimOf(tree).CLM_ClaimInformation].Position + 1;     // right after its CLM

        var issues = AppValidation.TransactionValidator().Validate(tree, new ISA(), new GS(), snipLevel: 4);

        Assert.Equal([nameof(SegmentErrorCode.RequiredSegmentMissing)],
            issues.Where(issue => issue is { Segment: "HI", LoopId: "2300" } && issue.SegmentPosition == position).Select(issue => issue.Code));
        Assert.DoesNotContain(issues, issue => issue.Code == TransactionCodes.InvalidDiagnosisPointer);
    }

    // Backs the rule's second condition, for an HI that IsValid didn't report missing: the scope's ReportedMissing is
    // empty, as it would be if IsValid ran below SNIP 2.
    [Fact]
    public void Without_an_HI_IsValid_reported_every_pointer_is_reported()
    {
        var scope = ScopeOf(Tree(p1: "1", p2: "2", hi: false));

        Assert.Equal(
            ["SV107-1: points to diagnosis 1, which the claim doesn't have.", "SV107-2: points to diagnosis 2, which the claim doesn't have."],
            _rule.Check(scope).Select(issue => issue.Message));
    }

    // Backs the rule's finding. The claim has two diagnoses unless a row gives others: "J020,,R509" leaves HI02 out.
    [Theory]
    [InlineData("3", null, "J020,R509", "SV107-1 " + TransactionCodes.InvalidDiagnosisPointer)]     // past the last one
    [InlineData("2", null, "J020,,R509", "SV107-1 " + TransactionCodes.InvalidDiagnosisPointer)]    // a position with no code
    [InlineData("13", null, Twelve, "SV107-1 " + TransactionCodes.InvalidDiagnosisPointer)]         // above 12
    [InlineData("0", null, "J020,R509", "SV107-1 " + TransactionCodes.InvalidDiagnosisPointer)]
    [InlineData("-1", null, "J020,R509", "SV107-1 " + TransactionCodes.InvalidDiagnosisPointer)]
    [InlineData("1", "3", "J020,R509", "SV107-2 " + TransactionCodes.InvalidDiagnosisPointer)]      // the second pointer
    [InlineData("12", null, Twelve, null)]                                                         // the last an HI holds
    [InlineData("A", null, "J020,R509", "SV107-1 " + nameof(DataElementErrorCode.InvalidCharacterInDataElement))]
    [InlineData("+3", null, "J020,R509", "SV107-1 " + nameof(DataElementErrorCode.InvalidCharacterInDataElement))]
    [InlineData("123", null, "J020,R509", "SV107-1 " + nameof(DataElementErrorCode.DataElementTooLong))]
    [InlineData(null, "1", "J020,R509", "SV107-1 " + nameof(DataElementErrorCode.RequiredDataElementMissing))] // empty SV107-1
    [InlineData("1", null, "J020,R509", null)]                                                     // empty SV107-2: not an error
    public void Each_wrong_pointer_is_reported_once(string? p1, string? p2, string diagnoses, string? expected)
    {
        var tree = Tree(p1: p1, p2: p2, diagnoses: diagnoses);
        var position = new SegmentIndex(tree)[LineOf(tree).SV1_ProfessionalService].Position;

        var issues = AppValidation.TransactionValidator().Validate(tree, new ISA(), new GS(), snipLevel: 4);

        Assert.Equal(expected is null ? [] : new[] { expected }, AboutThePointers(issues, position));
    }

    // The rows about the SV1 at this position and its SV107, as "location code": "SV1 RequiredSegmentMissing" for the
    // segment, or "SV107-2 InvalidDiagnosisPointer", whose location starts the message, ours and IsValid's alike.
    private static string[] AboutThePointers(IEnumerable<ValidationIssue> issues, int position) =>
    [
        .. issues
            .Where(issue => issue is { Segment: "SV1", ElementPosition: null or 7 } && issue.SegmentPosition == position)
            .Select(issue => issue.ElementPosition is null
                ? $"SV1 {issue.Code}"
                : $"{issue.Message[..issue.Message.IndexOfAny([' ', ':'])]} {issue.Code}"),
    ];

    // TwoSubscribers, whose claim A gets an HI with these diagnoses (comma-separated; an empty one leaves its position
    // out) unless hi is false, and whose first line gets an SV107 with these pointers unless sv107 is false.
    private static TS837P Tree(string? p1 = "1", string? p2 = null, string diagnoses = "J020,R509", bool hi = true, bool sv107 = true)
    {
        var tree = InMemory837P.TwoSubscribers();
        var codes = diagnoses.Split(',');
        C022_HealthCareCodeInformation_4? Other(int i) =>
            i < codes.Length && codes[i].Length > 0 ? new() { CodeListQualifierCode_01 = "ABF", IndustryCode_02 = codes[i] } : null;

        if (hi)
            ClaimOf(tree).AllHI = new()
            {
                HI_HealthCareDiagnosisCode = new()
                {
                    HealthCareCodeInformation_01 = new() { CodeListQualifierCode_01 = "ABK", IndustryCode_02 = codes[0] },
                    HealthCareCodeInformation_02 = Other(1), HealthCareCodeInformation_03 = Other(2),
                    HealthCareCodeInformation_04 = Other(3), HealthCareCodeInformation_05 = Other(4),
                    HealthCareCodeInformation_06 = Other(5), HealthCareCodeInformation_07 = Other(6),
                    HealthCareCodeInformation_08 = Other(7), HealthCareCodeInformation_09 = Other(8),
                    HealthCareCodeInformation_10 = Other(9), HealthCareCodeInformation_11 = Other(10),
                    HealthCareCodeInformation_12 = Other(11),
                },
            };
        LineOf(tree).SV1_ProfessionalService.CompositeDiagnosisCodePointer_07 =
            sv107 ? new() { DiagnosisCodePointer_01 = p1, DiagnosisCodePointer_02 = p2 } : null;
        return tree;
    }

    // Claim A's first line, with the labels IsValid reported missing (none by default).
    private static ServiceLineScope ScopeOf(TS837P tree, params string[] reportedMissing)
    {
        var transaction = new TransactionScope(tree, new ISA(), new GS(), reportedMissing.ToHashSet(), new SegmentIndex(tree));
        var loop2000A = tree.Loop2000A[0];
        var subscriber = new SubscriberScope(new BillingProviderScope(transaction, loop2000A), loop2000A.Loop2000B[0]);
        return new ServiceLineScope(new ClaimScope(subscriber, Patient: null, ClaimOf(tree)), LineOf(tree));
    }

    private static Loop_2300_837P ClaimOf(TS837P tree) => tree.Loop2000A[0].Loop2000B[0].Loop2300[0];

    private static Loop_2400_837P LineOf(TS837P tree) => ClaimOf(tree).Loop2400[0];
}
