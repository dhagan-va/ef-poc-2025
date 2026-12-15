using EdiConsole.Domain.Tracking;
using EdiConsole.Tests.Support;
using EdiConsole.Validation.CodeSets;
using EdiConsole.Validation.Transactions;
using EdiFabric.Core.ErrorCodes;
using EdiFabric.Core.Model.Edi.X12;
using EdiFabric.Templates.Hipaa5010;

namespace EdiConsole.Tests.Validation.Transactions;

/// <summary>
/// The place-of-service rule (SNIP 5), on <see cref="InMemory837P.TwoSubscribers"/>: claim A gets a CLM05, and its
/// first line an SV105. No EdiFabric operation is spent.
/// </summary>
/// <remarks>
/// Each condition in the rule's two <c>Check</c> methods names the test here that backs it, which has a row for each
/// case the condition's comment lists. Those tests run the validator as the app registers it, with the list the app
/// ships (11 and 19), and keep the rows about claim A's CLM05 or its first line's SV105, so a row shows who reports its
/// case, <c>IsValid</c> or the rule, and that the case is reported once. The rest check the level, the gate and what the
/// rule reports: its location and message.
/// </remarks>
public sealed class PlaceOfServiceRuleTests
{
    private const string Ours = TransactionCodes.UnknownPlaceOfServiceCode;

    private readonly PlaceOfServiceRule _rule = new(new ListedCodes("11", "19"));

    [Fact]
    public void A_place_of_service_off_the_list_is_reported_on_CLM05_1()
    {
        var scope = ClaimScopeOf(Tree(clm05: "99"));
        var clm = scope.Loop.CLM_ClaimInformation;

        var issue = Assert.Single(_rule.Check(scope));

        Assert.Equal(("0001", "A", Ours), (issue.TransactionSetControlNumber, issue.PatientControlNumber, issue.Code));
        Assert.Equal(("CLM", scope.Transaction.Segments[clm].Position, "2300", 5), (issue.Segment, issue.SegmentPosition, issue.LoopId, issue.ElementPosition));
        Assert.Equal("CLM05-1: 99 isn't on the place-of-service code list.", issue.Message);
    }

    [Fact]
    public void A_line_place_of_service_off_the_list_is_reported_on_SV105()
    {
        var scope = LineScopeOf(Tree(sv105: "99"));
        var sv1 = scope.Loop.SV1_ProfessionalService;

        var issue = Assert.Single(_rule.Check(scope));

        Assert.Equal(("0001", "A", Ours), (issue.TransactionSetControlNumber, issue.PatientControlNumber, issue.Code));
        Assert.Equal(("SV1", scope.Transaction.Segments[sv1].Position, "2400", 5), (issue.Segment, issue.SegmentPosition, issue.LoopId, issue.ElementPosition));
        Assert.Equal("SV105: 99 isn't on the place-of-service code list.", issue.Message);
    }

    [Fact]
    public void The_rule_judges_against_the_list_it_is_given()
    {
        var rule = new PlaceOfServiceRule(new ListedCodes("99"));

        Assert.Empty(rule.Check(ClaimScopeOf(Tree(clm05: "99"))));
        Assert.Empty(rule.Check(LineScopeOf(Tree(sv105: "99"))));
        Assert.Single(rule.Check(ClaimScopeOf(Tree(clm05: "11"))));
    }

    // Backs the claim's guard: CLM05-1 is a place of service (CLM05-2 = B).
    [Theory]
    [InlineData(true, "99", "A", "CLM05-2 " + nameof(DataElementErrorCode.InvalidCodeValue))]
    [InlineData(true, "99", null, "CLM05-2 " + nameof(DataElementErrorCode.RequiredDataElementMissing))]
    [InlineData(false, null, null, "CLM05 " + nameof(DataElementErrorCode.RequiredDataElementMissing))]   // no CLM05
    public void Only_a_claim_place_of_service_is_judged(bool withClm05, string? code, string? qualifier, string expected)
    {
        var tree = Tree(clm05: code, qualifier: qualifier);
        if (!withClm05)
            ClaimOf(tree).CLM_ClaimInformation.HealthCareServiceLocationInformation_05 = null;

        Assert.Equal([expected], AboutClm05(AtSnip5(tree), tree));
    }

    // Backs the claim's finding.
    [Theory]
    [InlineData("11", null)]                                                                       // on the list
    [InlineData("19", null)]
    [InlineData("99", "CLM05-1 " + Ours)]
    [InlineData("1", "CLM05-1 " + Ours)]                                                           // one character
    [InlineData("A1", "CLM05-1 " + Ours)]
    [InlineData("123", "CLM05-1 " + nameof(DataElementErrorCode.DataElementTooLong))]
    [InlineData(null, "CLM05-1 " + nameof(DataElementErrorCode.RequiredDataElementMissing))]       // empty CLM05-1
    public void Each_claim_place_of_service_off_the_list_is_reported_once(string? code, string? expected)
    {
        var tree = Tree(clm05: code);

        Assert.Equal(expected is null ? [] : new[] { expected }, AboutClm05(AtSnip5(tree), tree));
    }

    // Backs the line's guard and finding. Claim A's CLM05-1 is 11, which a line without SV105 takes.
    [Theory]
    [InlineData(true, null, null)]                                                                 // no SV105: not an error
    [InlineData(true, "19", null)]
    [InlineData(true, "99", "SV105 " + Ours)]
    [InlineData(true, "123", "SV105 " + nameof(DataElementErrorCode.DataElementTooLong))]
    [InlineData(false, null, "SV1 " + nameof(SegmentErrorCode.RequiredSegmentMissing))]            // no SV1
    public void Each_line_place_of_service_off_the_list_is_reported_once(bool withSv1, string? code, string? expected)
    {
        var tree = Tree(sv105: code);
        var position = new SegmentIndex(tree)[LineOf(tree).SV1_ProfessionalService].Position;
        if (!withSv1)
            LineOf(tree).SV1_ProfessionalService = null;

        var issues = AtSnip5(tree);

        Assert.Equal(expected is null ? [] : new[] { expected }, AppValidation.About(issues, "SV1", position, element: 5));
        Assert.DoesNotContain(AboutClm05(issues, tree), row => row.EndsWith(Ours));
    }

    [Fact]
    public void Below_SNIP_5_the_rule_doesnt_run()
    {
        var issues = AppValidation.TransactionValidator().Validate(Tree(clm05: "99", sv105: "99"), new ISA(), new GS(), snipLevel: 4);

        Assert.DoesNotContain(issues, issue => issue.Code == Ours);
    }

    // A loop over its maximum is a structural error, which closes the gate; this rule checks one value against a list,
    // so it still runs.
    [Fact]
    public void A_structural_error_doesnt_stop_the_rule()
    {
        var tree = Tree(clm05: "99");
        ClaimOf(tree).Loop2400 = InMemory837P.Claim("A", Enumerable.Repeat("1", 51).ToArray()).Loop2400;   // one over 50

        var issues = AtSnip5(tree);

        Assert.Contains(issues, issue => issue.Code == nameof(SegmentErrorCode.LoopExceedsMaximumUse));
        Assert.Equal(["CLM05-1 " + Ours], AboutClm05(issues, tree));
    }

    private static IReadOnlyList<ValidationIssue> AtSnip5(TS837P tree) =>
        AppValidation.TransactionValidator().Validate(tree, new ISA(), new GS(), snipLevel: 5);

    // The rows about claim A's CLM and its CLM05, such as "CLM05-1 UnknownPlaceOfServiceCode".
    private static string[] AboutClm05(IEnumerable<ValidationIssue> issues, TS837P tree) =>
        AppValidation.About(issues, "CLM", new SegmentIndex(tree)[ClaimOf(tree).CLM_ClaimInformation].Position, element: 5);

    // TwoSubscribers, whose claim A gets a CLM05 with this place of service and qualifier (CLM05-3 is 1, an original
    // claim), and whose first line gets this SV105.
    private static TS837P Tree(string? clm05 = "11", string? qualifier = "B", string? sv105 = null)
    {
        var tree = InMemory837P.TwoSubscribers();
        ClaimOf(tree).CLM_ClaimInformation.HealthCareServiceLocationInformation_05 = new()
        {
            FacilityTypeCode_01 = clm05, FacilityCodeQualifier_02 = qualifier, ClaimFrequencyTypeCode_03 = "1",
        };
        LineOf(tree).SV1_ProfessionalService.PlaceofServiceCode_05 = sv105;
        return tree;
    }

    // Claim A, as the walk gives it.
    private static ClaimScope ClaimScopeOf(TS837P tree)
    {
        var transaction = new TransactionScope(tree, new ISA(), new GS(), new HashSet<string>(), new SegmentIndex(tree));
        var loop2000A = tree.Loop2000A[0];
        var subscriber = new SubscriberScope(new BillingProviderScope(transaction, loop2000A), loop2000A.Loop2000B[0]);
        return new ClaimScope(subscriber, Patient: null, ClaimOf(tree));
    }

    // Claim A's first line, as the walk gives it.
    private static ServiceLineScope LineScopeOf(TS837P tree) => new(ClaimScopeOf(tree), LineOf(tree));

    private static Loop_2300_837P ClaimOf(TS837P tree) => tree.Loop2000A[0].Loop2000B[0].Loop2300[0];

    private static Loop_2400_837P LineOf(TS837P tree) => ClaimOf(tree).Loop2400[0];

    private sealed class ListedCodes(params string[] placesOfService) : ICodeSets
    {
        public IReadOnlySet<string> PlacesOfService { get; } = placesOfService.ToHashSet();
    }
}
