using EdiConsole.Domain.Tracking;

namespace EdiConsole.Validation.Transactions;

/// <summary>
/// SNIP 4: a subscriber who is a person (2010BA NM102 = 1) needs a member ID (NM108 and NM109).
/// </summary>
/// <remarks>
/// <para>
/// The template only pairs NM108 and NM109 (both or neither), so <c>IsValid</c> accepts a person with neither, even at
/// SNIP 4. A subscriber who isn't a person (NM102 = 2) may have neither.
/// </para>
/// <para>
/// Sources: Meritain's 837P Companion Guide v2.0 marks 2010BA NM108 and NM109 situational (p. 11). The condition,
/// "required when NM102 = 1", is the situational rule of HIPAA's 837P guide (005010X222A1), which Meritain's guide
/// doesn't print.
/// </para>
/// <para>
/// Each condition in <see cref="Check"/> says what it leaves to <c>IsValid</c>, and names the test in
/// SubscriberRulesTests that shows it.
/// </para>
/// </remarks>
public sealed class SubscriberIdRequiredRule : IValidationRule<SubscriberScope>
{
    private const string Person = "1";                          // NM102

    public byte? SnipLevel => 4;

    public IEnumerable<ValidationIssue> Check(SubscriberScope scope)
    {
        // Guard: the subscriber's name is there (2010BA NM1), with NM102, NM108 and NM109.
        // - no 2010BA: IsValid reports the whole loop, as one row ("2000B 2010BA").
        // Test: A_missing_subscriber_name_loop_is_reported_once_by_IsValid
        if (scope.Loop.AllNM1?.Loop2010BA?.NM1_SubscriberName is not { } nm1)
            yield break;

        // Finding: a person (NM102 = 1) with neither NM108 nor NM109. IsValid accepts it: the template only pairs the
        // two, both or neither.
        // - one without the other: IsValid reports the missing one (ConditionalRequiredDataElementMissing).
        // - NM102 = 2: not an error: a non-person entity may have no member ID.
        // - NM102 empty, or off the list: IsValid reports NM102 (RequiredDataElementMissing, InvalidCodeValue), so
        //   there's no person to judge.
        // Test: Each_missing_member_ID_is_reported_once
        if (nm1.EntityTypeQualifier_02 == Person
            && string.IsNullOrEmpty(nm1.IdentificationCodeQualifier_08)
            && string.IsNullOrEmpty(nm1.ResponseContactIdentifier_09))
            yield return scope.Issue(nm1, 9, TransactionCodes.SubscriberIdMissing,
                "the member ID is missing: NM108 and NM109 are required when the subscriber is a person (NM102 = 1).");
    }
}
