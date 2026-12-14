using EdiConsole.Domain.Tracking;

namespace EdiConsole.Validation.Transactions;

/// <summary>
/// SNIP 4: a subscriber who is the patient (SBR02 = 18) must be a person (2010BA NM102 = 1).
/// </summary>
/// <remarks>
/// <para>
/// A subscriber may be a person or not (2010BA NM102 = 1 or 2), but a patient is a person: 2010CA allows NM102 = 1
/// alone. When the subscriber is the patient there's no 2010CA, so this rule asks it of 2010BA. EdiFabric doesn't check
/// it, even at SNIP 4.
/// </para>
/// <para>
/// Sources: Meritain's 837P Companion Guide v2.0 lists 18 as SBR02's only value (p. 10), 1 and 2 for 2010BA NM102
/// (p. 11), and 1 alone for 2010CA NM102 (p. 15).
/// </para>
/// <para>
/// Each condition in <see cref="Check"/> says what it leaves to <c>IsValid</c>, and names the test in
/// SubscriberRulesTests that shows it.
/// </para>
/// </remarks>
public sealed class SubscriberPatientIsPersonRule : IValidationRule<SubscriberScope>
{
    private const string Self = "18";                           // SBR02: the subscriber is the patient
    private const string NonPerson = "2";                       // NM102: a non-person entity, such as a company

    public byte? SnipLevel => 4;

    public IEnumerable<ValidationIssue> Check(SubscriberScope scope)
    {
        // Guard: the subscriber is the patient (SBR02 = 18).
        // - SBR02 empty: not an error: the patient is a dependent (2000C), and the subscriber may be a person or not.
        // - SBR02 off the list: IsValid reports it (InvalidCodeValue).
        // - no SBR: IsValid reports it (RequiredSegmentMissing).
        // Test: Only_a_subscriber_who_is_the_patient_is_judged_by_the_patient_rules
        if (scope.Loop.SBR_SubscriberInformation?.IndividualRelationshipCode_02 != Self)
            yield break;

        // Guard: the subscriber's name is there (2010BA NM1), with NM102.
        // - no 2010BA: IsValid reports the whole loop, as one row ("2000B 2010BA").
        // Test: A_missing_subscriber_name_loop_is_reported_once_by_IsValid
        if (scope.Loop.AllNM1?.Loop2010BA?.NM1_SubscriberName is not { } nm1)
            yield break;

        // Finding: NM102 = 2, a non-person entity. IsValid accepts it: the guide allows 1 and 2 in 2010BA.
        // - NM102 empty: IsValid reports it (RequiredDataElementMissing).
        // - NM102 off the list, such as 3: IsValid reports it (InvalidCodeValue).
        // Test: Each_wrong_NM102_of_a_subscriber_patient_is_reported_once
        if (nm1.EntityTypeQualifier_02 == NonPerson)
            yield return scope.Issue(nm1, 2, TransactionCodes.SubscriberPatientNotPerson,
                "is 2, but the subscriber is the patient (SBR02 = 18), so the subscriber must be a person (1).");
    }
}
