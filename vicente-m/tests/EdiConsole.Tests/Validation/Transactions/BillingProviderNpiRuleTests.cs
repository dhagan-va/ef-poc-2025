using EdiConsole.Domain.Tracking;
using EdiConsole.Ingestion;
using EdiConsole.Tests.Support;
using EdiConsole.Validation.Transactions;
using EdiFabric.Core.ErrorCodes;
using EdiFabric.Core.Model.Edi.X12;
using EdiFabric.Templates.Hipaa5010;
using Microsoft.Extensions.Options;

namespace EdiConsole.Tests.Validation.Transactions;

/// <summary>
/// The billing NPI policy, on <see cref="InMemory837P.TwoSubscribers"/> whose billing provider gets a 2010AA: by default
/// an organization with an NPI. No EdiFabric operation is spent.
/// </summary>
/// <remarks>
/// Each condition in the rule's <c>Check</c> names the test here that backs it, which has a row for each case the
/// condition's comment lists. Those tests run the validator as the app registers it, so a row shows who reports its
/// case, <c>IsValid</c> or the rule, and that the case is reported once. The policy runs from SNIP 3, and
/// <c>IsValid</c> checks more from one level to the next, so each row names its level.
/// </remarks>
public sealed class BillingProviderNpiRuleTests
{
    private const string Npi = "1234567893";
    private const string Ours = TransactionCodes.BillingProviderNpiMissing;

    private readonly BillingProviderNpiRule _rule = new(Options.Create(new IngestionOptions()));

    [Fact]
    public void A_billing_provider_with_an_NPI_passes()
    {
        Assert.Empty(_rule.Check(ScopeOf(Tree())));
    }

    [Fact]
    public void A_billing_provider_without_an_NPI_is_reported_on_NM109()
    {
        var scope = ScopeOf(Tree(nm108: null, nm109: null));
        var nm1 = scope.Loop.AllNM1.Loop2010AA.NM1_BillingProviderName;

        var issue = Assert.Single(_rule.Check(scope));

        Assert.Equal(("0001", null, Ours), (issue.TransactionSetControlNumber, issue.PatientControlNumber, issue.Code));
        Assert.Equal(("NM1", scope.Transaction.Segments[nm1].Position, "2010AA", 9), (issue.Segment, issue.SegmentPosition, issue.LoopId, issue.ElementPosition));
        Assert.Equal("NM109: the billing provider's NPI is missing: NM108 (XX) and NM109 are required.", issue.Message);
    }

    // Backs the rule's first condition: the policy is on.
    [Theory]
    [InlineData(true, "NM109 " + Ours)]
    [InlineData(false, null)]                                                           // off: not an error
    public void Only_a_policy_that_is_on_reports_a_missing_NPI(bool required, string? expected)
    {
        var issues = AppIssues(Tree(nm108: null, nm109: null), snipLevel: 4, settings => settings.RequireBillingNpi = required);

        AssertReportedOnce(expected, AboutNpi(issues));
    }

    // Backs the rule's second condition: the billing provider's name loop (2010AA). Without it, the rule would report
    // if it went on: the billing provider has no NPI.
    [Theory]
    [InlineData(4, nameof(SegmentErrorCode.RequiredSegmentMissing))]
    [InlineData(2, nameof(SegmentErrorCode.RequiredSegmentMissing))]
    [InlineData(1, null)]                                                               // below SNIP 2: not reported
    public void A_missing_billing_provider_name_loop_is_reported_once_by_IsValid(byte snipLevel, string? expected)
    {
        var tree = Tree(nm108: null, nm109: null);
        tree.Loop2000A[0].AllNM1.Loop2010AA = null;

        var issues = AppIssues(tree, snipLevel);

        AssertReportedOnce(expected, issues.Where(issue => issue is { LoopId: "2000A", Segment: "2010AA" }).Select(issue => issue.Code));
        Assert.DoesNotContain(issues, issue => issue.Code == Ours);
    }

    // Backs the rule's level and its finding. Rows read "NM109 Code": the element, then who reported it.
    [Theory]
    [InlineData(4, "XX", Npi, null)]                                                    // an NPI: not an error
    [InlineData(4, null, null, "NM109 " + Ours)]                                         // ours: IsValid accepts it
    [InlineData(3, null, null, "NM109 " + Ours)]                                         // the policy runs from SNIP 3
    [InlineData(7, null, null, "NM109 " + Ours)]
    [InlineData(2, null, null, null)]                                                   // below SNIP 3: no NPI check
    [InlineData(3, "XX", null, "NM109 " + nameof(DataElementErrorCode.ConditionalRequiredDataElementMissing))]
    [InlineData(3, null, Npi, "NM108 " + nameof(DataElementErrorCode.ConditionalRequiredDataElementMissing))]
    [InlineData(2, "XX", null, null)]
    [InlineData(2, null, Npi, null)]
    [InlineData(4, "24", "123456789", "NM108 " + nameof(DataElementErrorCode.InvalidCodeValue))]
    public void Each_missing_NPI_is_reported_once(byte snipLevel, string? nm108, string? nm109, string? expected)
    {
        var issues = AppIssues(Tree(nm108: nm108, nm109: nm109), snipLevel);

        AssertReportedOnce(expected, AboutNpi(issues));
    }

    [Fact]
    public void A_structural_error_skips_the_rule()
    {
        var tree = Tree(nm108: null, nm109: null);
        tree.Loop2000A[0].Loop2000B[0].Loop2300[0].Loop2400 = InMemory837P.Claim("A", Enumerable.Repeat("1", 51).ToArray()).Loop2400;   // one over 50

        var issues = AppIssues(tree, snipLevel: 4);

        Assert.Contains(issues, issue => issue.Code == nameof(SegmentErrorCode.LoopExceedsMaximumUse));
        Assert.Empty(AboutNpi(issues));
    }

    // What a case expects to be reported about one thing: once (its code), or not at all (null).
    private static void AssertReportedOnce(string? expected, IEnumerable<string> reported) =>
        Assert.Equal(expected is null ? [] : new[] { expected }, reported);

    // What the validator, as the app registers it (IsValid and every rule), reports at that level, with those settings.
    private static IReadOnlyList<ValidationIssue> AppIssues(TS837P tree, byte snipLevel, Action<IngestionOptions>? settings = null) =>
        AppValidation.TransactionValidator(settings).Validate(tree, new ISA(), new GS(), snipLevel);

    // The rows about the billing provider's NM108 and NM109, as "location code": "NM109 BillingProviderNpiMissing".
    private static IEnumerable<string> AboutNpi(IEnumerable<ValidationIssue> issues) => issues
        .Where(issue => issue is { LoopId: "2010AA", Segment: "NM1", ElementPosition: 8 or 9 })
        .Select(issue => $"{issue.Message[..issue.Message.IndexOfAny([' ', ':'])]} {issue.Code}");

    // TwoSubscribers, whose billing provider gets a 2010AA with only its NM1: an organization, with this NM108 and NM109.
    private static TS837P Tree(string? nm108 = "XX", string? nm109 = Npi)
    {
        var tree = InMemory837P.TwoSubscribers();
        tree.Loop2000A[0].AllNM1 = new()
        {
            Loop2010AA = new()
            {
                NM1_BillingProviderName = new()
                {
                    EntityIdentifierCode_01 = "85", EntityTypeQualifier_02 = "2", ResponseContactLastorOrganizationName_03 = "CLINIC",
                    IdentificationCodeQualifier_08 = nm108, ResponseContactIdentifier_09 = nm109,
                },
            },
        };
        return tree;
    }

    private static BillingProviderScope ScopeOf(TS837P tree) =>
        new(new TransactionScope(tree, new ISA(), new GS(), new HashSet<string>(), new SegmentIndex(tree)), tree.Loop2000A[0]);
}
