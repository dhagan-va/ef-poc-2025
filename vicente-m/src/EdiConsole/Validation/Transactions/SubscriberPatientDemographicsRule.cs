using EdiConsole.Domain.Tracking;

namespace EdiConsole.Validation.Transactions;

/// <summary>
/// SNIP 4: a subscriber who is the patient (SBR02 = 18) needs a DMG in 2010BA, the patient's birth date and gender.
/// </summary>
/// <remarks>
/// <para>
/// The template marks 2010BA DMG situational, so <c>IsValid</c> never reports it missing, even at SNIP 4. Without this
/// rule, a claim is stored with no birth date or gender for its patient.
/// </para>
/// <para>
/// Sources: Meritain's 837P Companion Guide v2.0 marks 2010BA DMG situational (p. 12) and lists 18 as SBR02's only
/// value (p. 10). The condition, "required when the subscriber is the patient", is the situational rule of HIPAA's
/// 837P guide (005010X222A1), which Meritain's guide doesn't print.
/// </para>
/// <para>
/// Each condition in <see cref="Check"/> says what it leaves to <c>IsValid</c>, and names the test in
/// SubscriberRulesTests that shows it.
/// </para>
/// </remarks>
public sealed class SubscriberPatientDemographicsRule : IValidationRule<SubscriberScope>
{
    private const string Self = "18";                           // SBR02: the subscriber is the patient

    public byte? SnipLevel => 4;

    public IEnumerable<ValidationIssue> Check(SubscriberScope scope)
    {
        // Guard: the subscriber is the patient (SBR02 = 18).
        // - SBR02 empty: the patient is a dependent, whose own DMG (2010CA) is required: IsValid reports it if it's
        //   missing (RequiredSegmentMissing).
        // - SBR02 off the list: IsValid reports it (InvalidCodeValue).
        // - no SBR: IsValid reports it (RequiredSegmentMissing).
        // Tests: Only_a_subscriber_who_is_the_patient_is_judged_by_the_patient_rules; for the dependent's DMG,
        // The_position_after_the_segment_before_a_missing_DMG_is_the_one_IsValid_gives
        if (scope.Loop.SBR_SubscriberInformation?.IndividualRelationshipCode_02 != Self)
            yield break;

        // Guard: the subscriber's name loop is there (2010BA, with its NM1), where the DMG belongs.
        // - no 2010BA: IsValid reports the whole loop, as one row ("2000B 2010BA"). A missing DMG in it would be a
        //   second row for the same gap.
        // Test: A_missing_subscriber_name_loop_is_reported_once_by_IsValid
        if (scope.Loop.AllNM1?.Loop2010BA is not { NM1_SubscriberName: { } nm1 } loop2010BA)
            yield break;

        // Guard: no DMG.
        // - a DMG that's there: IsValid judges its elements, which the guide requires: a missing or bad one is reported
        //   (e.g. RequiredDataElementMissing, InvalidDate).
        // Test: Each_DMG_problem_of_a_subscriber_patient_is_reported_once
        if (loop2010BA.DMG_SubscriberDemographicInformation is not null)
            yield break;

        // Finding: no DMG. IsValid accepts it: the template marks it situational. It goes right after the segment
        // before it, N4, else N3, else NM1, which is where IsValid places a missing segment.
        // Tests: Each_DMG_problem_of_a_subscriber_patient_is_reported_once; for the position,
        // A_subscriber_patient_without_a_DMG_gets_it_reported_missing_after_the_segment_before_it, and against IsValid
        // on the dependent's loop (2010CA, the same segments),
        // The_position_after_the_segment_before_a_missing_DMG_is_the_one_IsValid_gives
        var before = (object?)loop2010BA.N4_SubscriberCity_State_ZIPCode ?? (object?)loop2010BA.N3_SubscriberAddress ?? nm1;
        yield return scope.Missing("DMG", "2010BA", after: before, TransactionCodes.SubscriberDemographicsMissing,
            "DMG is missing in 2010BA: it's required when the subscriber is the patient (SBR02 = 18), " +
            "for the patient's birth date and gender.");
    }
}
