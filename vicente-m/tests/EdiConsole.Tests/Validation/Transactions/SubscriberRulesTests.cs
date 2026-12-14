using EdiConsole.Domain.Tracking;
using EdiConsole.Tests.Support;
using EdiConsole.Validation;
using EdiConsole.Validation.Transactions;
using EdiFabric.Core.ErrorCodes;
using EdiFabric.Core.Model.Edi;
using EdiFabric.Core.Model.Edi.ErrorContexts;
using EdiFabric.Core.Model.Edi.X12;
using EdiFabric.Templates.Hipaa5010;
using Microsoft.Extensions.DependencyInjection;

namespace EdiConsole.Tests.Validation.Transactions;

/// <summary>
/// The three subscriber rules (SNIP 4), on <see cref="InMemory837P.TwoSubscribers"/> whose first subscriber gets an SBR
/// and a 2010BA: by default a person who is the patient, with a member ID, an address and a DMG. No EdiFabric operation
/// is spent.
/// </summary>
/// <remarks>
/// Each condition in a rule's <c>Check</c> names the test here that backs it, which has a row for each case the
/// condition's comment lists. Those tests run the validator as the app registers it, so a row shows who reports its
/// case, <c>IsValid</c> or the rule, and that the case is reported once. The rest check what a rule reports: its
/// location, message and position.
/// </remarks>
public sealed class SubscriberRulesTests
{
    private readonly SubscriberPatientIsPersonRule _isPerson = new();
    private readonly SubscriberPatientDemographicsRule _demographics = new();
    private readonly SubscriberIdRequiredRule _memberId = new();

    [Fact]
    public void A_subscriber_patient_who_is_a_person_with_an_ID_and_a_DMG_passes()
    {
        var scope = ScopeOf(Tree());

        Assert.Empty(_isPerson.Check(scope).Concat(_demographics.Check(scope)).Concat(_memberId.Check(scope)));
    }

    // Backs the condition both patient rules start with: the subscriber is the patient (SBR02 = 18). The subscriber
    // isn't a person and has no DMG, so either rule would report if it went on.
    [Theory]
    [InlineData(true, null, null)]                                                       // SBR02 empty: not an error
    [InlineData(true, "01", nameof(DataElementErrorCode.InvalidCodeValue))]              // off the list (Meritain, p. 10)
    [InlineData(false, null, nameof(SegmentErrorCode.RequiredSegmentMissing))]           // no SBR
    public void Only_a_subscriber_who_is_the_patient_is_judged_by_the_patient_rules(bool withSbr, string? sbr02, string? code)
    {
        var tree = Tree(sbr02: sbr02, nm102: "2", dmg: false);
        if (!withSbr)
            tree.Loop2000A[0].Loop2000B[0].SBR_SubscriberInformation = null;

        var issues = AppIssuesAboutTheFirstSubscriber(tree);

        AssertReportedOnce(code, issues.Where(issue => issue is { LoopId: "2000B", Segment: "SBR" }).Select(issue => issue.Code));
        Assert.DoesNotContain(issues, issue => issue.Code is TransactionCodes.SubscriberPatientNotPerson or TransactionCodes.SubscriberDemographicsMissing);
    }

    // Backs the condition all three rules start with: the subscriber's name (2010BA NM1). Without the loop, each rule
    // would report if it went on: the subscriber is the patient, a person with no member ID, and has no DMG.
    [Fact]
    public void A_missing_subscriber_name_loop_is_reported_once_by_IsValid()
    {
        var tree = Tree(nm108: null, nm109: null, dmg: false);
        tree.Loop2000A[0].Loop2000B[0].AllNM1.Loop2010BA = null;

        var issues = AppIssuesAboutTheFirstSubscriber(tree);

        AssertReportedOnce(nameof(SegmentErrorCode.RequiredSegmentMissing),
            issues.Where(issue => issue is { LoopId: "2000B", Segment: "2010BA" }).Select(issue => issue.Code));
        Assert.DoesNotContain(issues, issue => issue.LoopId == "2010BA");
    }

    [Fact]
    public void A_subscriber_patient_who_isnt_a_person_is_reported_on_NM102()
    {
        var scope = ScopeOf(Tree(nm102: "2"));
        var nm1 = NM1Of(scope);

        var issue = Assert.Single(_isPerson.Check(scope));

        Assert.Equal(("0001", null, TransactionCodes.SubscriberPatientNotPerson), (issue.TransactionSetControlNumber, issue.PatientControlNumber, issue.Code));
        Assert.Equal(("NM1", scope.Transaction.Segments[nm1].Position, "2010BA", 2), (issue.Segment, issue.SegmentPosition, issue.LoopId, issue.ElementPosition));
        Assert.Equal("NM102: is 2, but the subscriber is the patient (SBR02 = 18), so the subscriber must be a person (1).", issue.Message);
    }

    // Backs SubscriberPatientIsPersonRule's finding.
    [Theory]
    [InlineData("2", TransactionCodes.SubscriberPatientNotPerson)]                       // ours: IsValid accepts it
    [InlineData("3", nameof(DataElementErrorCode.InvalidCodeValue))]                     // off the list (Meritain, p. 11)
    [InlineData("", nameof(DataElementErrorCode.RequiredDataElementMissing))]
    public void Each_wrong_NM102_of_a_subscriber_patient_is_reported_once(string nm102, string code)
    {
        var issues = AppIssuesAboutTheFirstSubscriber(Tree(nm102: nm102));

        AssertReportedOnce(code, issues.Where(issue => issue is { LoopId: "2010BA", Segment: "NM1", ElementPosition: 2 }).Select(issue => issue.Code));
    }

    [Theory]
    [InlineData(true, true, "N4")]
    [InlineData(false, true, "N4")]
    [InlineData(true, false, "N3")]
    [InlineData(false, false, "NM1")]
    public void A_subscriber_patient_without_a_DMG_gets_it_reported_missing_after_the_segment_before_it(bool n3, bool n4, string before)
    {
        var tree = Tree(n3: n3, n4: n4, dmg: false);
        var scope = ScopeOf(tree);
        var loop2010BA = tree.Loop2000A[0].Loop2000B[0].AllNM1.Loop2010BA;
        object anchor = before switch { "N4" => loop2010BA.N4_SubscriberCity_State_ZIPCode, "N3" => loop2010BA.N3_SubscriberAddress, _ => loop2010BA.NM1_SubscriberName };

        var issue = Assert.Single(_demographics.Check(scope));

        Assert.Equal((TransactionCodes.SubscriberDemographicsMissing, "DMG", "2010BA", (int?)null), (issue.Code, issue.Segment, issue.LoopId, issue.ElementPosition));
        Assert.Equal(scope.Transaction.Segments[anchor].Position + 1, issue.SegmentPosition);
        Assert.StartsWith("DMG is missing in 2010BA: it's required when the subscriber is the patient (SBR02 = 18)", issue.Message);
    }

    // Backs SubscriberPatientDemographicsRule's last condition, a DMG that is there, and its finding, no DMG.
    [Theory]
    [InlineData(false, "19800101", "F", TransactionCodes.SubscriberDemographicsMissing)] // ours: IsValid accepts it
    [InlineData(true, "19800101", null, nameof(DataElementErrorCode.RequiredDataElementMissing))] // no gender
    [InlineData(true, "19801399", "F", nameof(DataElementErrorCode.InvalidDate))]
    public void Each_DMG_problem_of_a_subscriber_patient_is_reported_once(bool dmg, string birthDate, string? gender, string code)
    {
        var issues = AppIssuesAboutTheFirstSubscriber(Tree(dmg: dmg, birthDate: birthDate, gender: gender));

        AssertReportedOnce(code, issues.Where(issue => issue is { LoopId: "2010BA", Segment: "DMG" }).Select(issue => issue.Code));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void The_position_after_the_segment_before_a_missing_DMG_is_the_one_IsValid_gives(bool n3, bool n4)
    {
        // IsValid never reports the subscriber's DMG (situational), but it reports a dependent's (2010CA, required), in a
        // loop of the same shape: NM1, N3, N4, DMG. A missing DMG is placed right after the last segment before it.
        var tree = InMemory837P.TwoSubscribers();
        var loop2010CA = new Loop_2010CA_837P
        {
            NM1_PatientName = new() { EntityIdentifierCode_01 = "QC", EntityTypeQualifier_02 = "1", ResponseContactLastorOrganizationName_03 = "SMITH" },
            N3_PatientAddress = n3 ? new() { ResponseContactAddressLine_01 = "1 MAIN ST" } : null,
            N4_PatientCity_State_ZIPCode = n4 ? new() { AdditionalPatientInformationContactCityName_01 = "TOWN" } : null,
        };
        tree.Loop2000A[0].Loop2000B[1].Loop2000C[0].Loop2010CA = loop2010CA;
        var transaction = new TransactionScope(tree, new ISA(), new GS(), new HashSet<string>(), new SegmentIndex(tree));
        var before = (object?)loop2010CA.N4_PatientCity_State_ZIPCode ?? (object?)loop2010CA.N3_PatientAddress ?? loop2010CA.NM1_PatientName;

        tree.IsValid(out MessageErrorContext result, new ValidationSettings { ValidationLevel = ValidationLevel.LimitsAndCodes_SNIP2 });

        var reported = Assert.Single(result.Errors, error => (error.Name, error.LoopId) == ("DMG", "2010CA"));
        Assert.Equal(SegmentErrorCode.RequiredSegmentMissing, Assert.Single(reported.Codes));
        Assert.Equal(reported.Position, transaction.Missing("DMG", "2010CA", before, "Code", "message").SegmentPosition);
    }

    [Fact]
    public void A_person_without_a_member_ID_is_reported_on_NM109()
    {
        var scope = ScopeOf(Tree(nm108: null, nm109: null));

        var issue = Assert.Single(_memberId.Check(scope));

        Assert.Equal((TransactionCodes.SubscriberIdMissing, "NM1", scope.Transaction.Segments[NM1Of(scope)].Position, "2010BA", 9),
            (issue.Code, issue.Segment, issue.SegmentPosition, issue.LoopId, issue.ElementPosition));
        Assert.Equal("NM109: the member ID is missing: NM108 and NM109 are required when the subscriber is a person (NM102 = 1).", issue.Message);
    }

    // Backs SubscriberIdRequiredRule's finding. NM108 and NM109 are reported on element 8 or 9: "8 Code".
    [Theory]
    [InlineData("1", null, null, "9 " + TransactionCodes.SubscriberIdMissing)]          // ours: IsValid accepts it
    [InlineData("1", "MI", null, "9 " + nameof(DataElementErrorCode.ConditionalRequiredDataElementMissing))]
    [InlineData("1", null, "W123", "8 " + nameof(DataElementErrorCode.ConditionalRequiredDataElementMissing))]
    [InlineData("2", null, null, null)]                                                 // not a person: not an error
    [InlineData("3", null, null, null)]                                                 // IsValid reports NM102 instead
    [InlineData("", null, null, null)]
    public void Each_missing_member_ID_is_reported_once(string nm102, string? nm108, string? nm109, string? elementAndCode)
    {
        var issues = AppIssuesAboutTheFirstSubscriber(Tree(nm102: nm102, nm108: nm108, nm109: nm109));

        AssertReportedOnce(elementAndCode, issues.Where(issue => issue is { LoopId: "2010BA", Segment: "NM1", ElementPosition: 8 or 9 })
            .Select(issue => $"{issue.ElementPosition} {issue.Code}"));
    }

    // What a case expects to be reported about one thing: once (its code), or not at all (null).
    private static void AssertReportedOnce(string? expected, IEnumerable<string> reported) =>
        Assert.Equal(expected is null ? [] : new[] { expected }, reported);

    // What the validator, as the app registers it (rules and all), reports about the first subscriber: the issues before
    // the second subscriber's HL. The second has no SBR or 2010BA, which IsValid reports too.
    private static IReadOnlyList<ValidationIssue> AppIssuesAboutTheFirstSubscriber(TS837P tree)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddValidation();
        var validator = services.BuildServiceProvider().GetRequiredService<ITransactionValidator>();
        var second = new SegmentIndex(tree)[tree.Loop2000A[0].Loop2000B[1].HL_SubscriberHierarchicalLevel].Position;

        return [.. validator.Validate(tree, new ISA(), new GS(), snipLevel: 4).Where(issue => issue.SegmentPosition < second)];
    }

    // TwoSubscribers, whose first subscriber (claims A and B) gets an SBR and a 2010BA.
    private static TS837P Tree(string? sbr02 = "18", string nm102 = "1", string? nm108 = "MI", string? nm109 = "W123",
        bool n3 = true, bool n4 = true, bool dmg = true, string birthDate = "19800101", string? gender = "F")
    {
        var tree = InMemory837P.TwoSubscribers();
        var subscriber = tree.Loop2000A[0].Loop2000B[0];
        subscriber.SBR_SubscriberInformation = new() { PayerResponsibilitySequenceNumberCode_01 = "P", IndividualRelationshipCode_02 = sbr02, ClaimFilingIndicatorCode_09 = "CI" };
        subscriber.AllNM1 = new()
        {
            Loop2010BA = new()
            {
                NM1_SubscriberName = new()
                {
                    EntityIdentifierCode_01 = "IL", EntityTypeQualifier_02 = nm102, ResponseContactLastorOrganizationName_03 = "SMITH",
                    IdentificationCodeQualifier_08 = nm108, ResponseContactIdentifier_09 = nm109,
                },
                N3_SubscriberAddress = n3 ? new() { ResponseContactAddressLine_01 = "1 MAIN ST" } : null,
                N4_SubscriberCity_State_ZIPCode = n4 ? new() { AdditionalPatientInformationContactCityName_01 = "TOWN" } : null,
                DMG_SubscriberDemographicInformation = dmg ? new() { DateTimePeriodFormatQualifier_01 = "D8", DependentBirthDate_02 = birthDate, DependentGenderCode_03 = gender } : null,
            },
        };
        return tree;
    }

    private static SubscriberScope ScopeOf(TS837P tree)
    {
        var transaction = new TransactionScope(tree, new ISA(), new GS(), new HashSet<string>(), new SegmentIndex(tree));
        var loop2000A = tree.Loop2000A[0];
        return new SubscriberScope(new BillingProviderScope(transaction, loop2000A), loop2000A.Loop2000B[0]);
    }

    private static NM1_SubscriberName_5 NM1Of(SubscriberScope scope) => scope.Loop.AllNM1.Loop2010BA.NM1_SubscriberName;
}
