using EdiConsole.Domain.Tracking;
using EdiConsole.Tests.Support;
using EdiConsole.Validation.Transactions;
using EdiFabric.Core.ErrorCodes;
using EdiFabric.Core.Model.Edi.X12;
using EdiFabric.Templates.Hipaa5010;

namespace EdiConsole.Tests.Validation.Transactions;

/// <summary>
/// The HCPCS procedure rule (SNIP 5), on <see cref="InMemory837P.TwoSubscribers"/>: claim A's first line gets an
/// SV101. No EdiFabric operation is spent.
/// </summary>
/// <remarks>
/// Each condition in the rule's <c>Check</c> names the test here that backs it, which has a row for each case the
/// condition's comment lists. Those tests run the validator as the app registers it, with the list the app ships
/// (86663, 87070, 99213, 99214), and keep the rows about that line's SV1 and its SV101, so a row shows who reports its
/// case, <c>IsValid</c> or the rule, and that the case is reported once. The rest check the level, the gate and what the
/// rule reports: its location and message.
/// </remarks>
public sealed class ProcedureCodeRuleTests
{
    private const string Ours = TransactionCodes.UnknownProcedureCode;
    private const string FortyEight = "123456789012345678901234567890123456789012345678";    // the longest IsValid accepts
    private const string FortyNine = FortyEight + "9";                                       // one over

    private readonly ProcedureCodeRule _rule = new(ListedCodes.WithProcedures("99213"));

    [Fact]
    public void A_procedure_off_the_list_is_reported_on_SV101_2()
    {
        var scope = ScopeOf(Tree("HC", "99999"));
        var sv1 = scope.Loop.SV1_ProfessionalService;

        var issue = Assert.Single(_rule.Check(scope));

        Assert.Equal(("0001", "A", Ours), (issue.TransactionSetControlNumber, issue.PatientControlNumber, issue.Code));
        Assert.Equal(("SV1", scope.Transaction.Segments[sv1].Position, "2400", 1), (issue.Segment, issue.SegmentPosition, issue.LoopId, issue.ElementPosition));
        Assert.Equal("SV101-2: 99999 isn't on the HCPCS code list.", issue.Message);
    }

    [Fact]
    public void The_rule_judges_against_the_list_it_is_given()
    {
        var rule = new ProcedureCodeRule(ListedCodes.WithProcedures("99999"));

        Assert.Empty(rule.Check(ScopeOf(Tree("HC", "99999"))));
        Assert.Single(rule.Check(ScopeOf(Tree("HC", "99213"))));
    }

    // Backs the rule's guard: the line has an HCPCS procedure code (SV1, with SV101-1 = HC).
    [Theory]
    [InlineData(false, true, "HC", "99999", "SV1 " + nameof(SegmentErrorCode.RequiredSegmentMissing))]           // no SV1
    [InlineData(true, false, null, null, "SV101 " + nameof(DataElementErrorCode.RequiredDataElementMissing))]     // no SV101
    [InlineData(true, true, "ER", "99999", null)]                                                                // another list
    [InlineData(true, true, "IV", "99999", null)]
    [InlineData(true, true, "WK", "99999", null)]
    [InlineData(true, true, "XX", "99999", "SV101-1 " + nameof(DataElementErrorCode.InvalidCodeValue))]
    public void Only_HCPCS_codes_are_judged(bool withSv1, bool withSv101, string? qualifier, string? code, string? expected)
    {
        var tree = Tree(qualifier, code, withSv101);
        var position = new SegmentIndex(tree)[LineOf(tree).SV1_ProfessionalService].Position;
        if (!withSv1)
            LineOf(tree).SV1_ProfessionalService = null;

        Assert.Equal(expected is null ? [] : new[] { expected }, AppValidation.About(AtSnip5(tree), "SV1", position, element: 1));
    }

    // Backs the rule's finding.
    [Theory]
    [InlineData("99213", null)]                                                                    // on the list
    [InlineData("86663", null)]
    [InlineData("99999", "SV101-2 " + Ours)]
    [InlineData("A0021", "SV101-2 " + Ours)]                                                       // not one the samples use
    [InlineData("9921", "SV101-2 " + Ours)]
    [InlineData(FortyEight, "SV101-2 " + Ours)]
    [InlineData(null, "SV101-2 " + nameof(DataElementErrorCode.RequiredDataElementMissing))]       // empty SV101-2
    [InlineData(FortyNine, "SV101-2 " + nameof(DataElementErrorCode.DataElementTooLong))]
    public void Each_procedure_off_the_list_is_reported_once(string? code, string? expected)
    {
        var tree = Tree("HC", code);

        Assert.Equal(expected is null ? [] : new[] { expected }, AboutSv101(AtSnip5(tree), tree));
    }

    [Fact]
    public void Below_SNIP_5_the_rule_doesnt_run()
    {
        var issues = AppValidation.TransactionValidator().Validate(Tree("HC", "99999"), new ISA(), new GS(), snipLevel: 4);

        Assert.DoesNotContain(issues, issue => issue.Code == Ours);
    }

    // A loop over its maximum is a structural error, which closes the gate; this rule checks one value against a list,
    // so it still runs.
    [Fact]
    public void A_structural_error_doesnt_stop_the_rule()
    {
        var tree = InMemory837P.TwoSubscribers();
        ClaimOf(tree).Loop2400 = InMemory837P.Claim("A", Enumerable.Repeat("1", 51).ToArray()).Loop2400;   // one over 50
        LineOf(tree).SV1_ProfessionalService.CompositeMedicalProcedureIdentifier_01 = new()
        {
            ProductorServiceIDQualifier_01 = "HC", ProcedureCode_02 = "99999",
        };

        var issues = AtSnip5(tree);

        Assert.Contains(issues, issue => issue.Code == nameof(SegmentErrorCode.LoopExceedsMaximumUse));
        Assert.Equal(["SV101-2 " + Ours], AboutSv101(issues, tree));
    }

    private static IReadOnlyList<ValidationIssue> AtSnip5(TS837P tree) =>
        AppValidation.TransactionValidator().Validate(tree, new ISA(), new GS(), snipLevel: 5);

    // The rows about claim A's first line's SV1 and its SV101, such as "SV101-2 UnknownProcedureCode".
    private static string[] AboutSv101(IEnumerable<ValidationIssue> issues, TS837P tree) =>
        AppValidation.About(issues, "SV1", new SegmentIndex(tree)[LineOf(tree).SV1_ProfessionalService].Position, element: 1);

    // TwoSubscribers, whose claim A's first line gets an SV101 with this qualifier and code, unless withSv101 is false.
    private static TS837P Tree(string? qualifier, string? code, bool withSv101 = true)
    {
        var tree = InMemory837P.TwoSubscribers();
        LineOf(tree).SV1_ProfessionalService.CompositeMedicalProcedureIdentifier_01 = withSv101
            ? new() { ProductorServiceIDQualifier_01 = qualifier, ProcedureCode_02 = code }
            : null;
        return tree;
    }

    // Claim A's first line, as the walk gives it.
    private static ServiceLineScope ScopeOf(TS837P tree)
    {
        var transaction = new TransactionScope(tree, new ISA(), new GS(), new HashSet<string>(), new SegmentIndex(tree));
        var loop2000A = tree.Loop2000A[0];
        var subscriber = new SubscriberScope(new BillingProviderScope(transaction, loop2000A), loop2000A.Loop2000B[0]);
        return new ServiceLineScope(new ClaimScope(subscriber, Patient: null, ClaimOf(tree)), LineOf(tree));
    }

    private static Loop_2300_837P ClaimOf(TS837P tree) => tree.Loop2000A[0].Loop2000B[0].Loop2300[0];

    private static Loop_2400_837P LineOf(TS837P tree) => ClaimOf(tree).Loop2400[0];
}
