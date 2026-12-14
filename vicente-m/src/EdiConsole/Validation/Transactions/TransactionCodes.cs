namespace EdiConsole.Validation.Transactions;

/// <summary>
/// The codes our transaction rules store in <c>ValidationIssue.Code</c>. Stable: queries filter on them, so they are
/// never reworded. The message may be sent to the submitter, so it's in X12 terms (docs/ValidationIssue-Design.md).
/// </summary>
public static class TransactionCodes
{
    /// <summary>
    /// The subscriber is the patient (SBR02 = 18) but isn't a person (2010BA NM102 = 2). Stored on that NM1,
    /// element 2.
    /// </summary>
    public const string SubscriberPatientNotPerson = "SubscriberPatientNotPerson";

    /// <summary>
    /// The subscriber is the patient (SBR02 = 18) and has no DMG in 2010BA, so the patient has no birth date or gender.
    /// Stored as a missing DMG, at the position it would have.
    /// </summary>
    public const string SubscriberDemographicsMissing = "SubscriberDemographicsMissing";

    /// <summary>
    /// The subscriber is a person (2010BA NM102 = 1) and has no member ID: neither NM108 nor NM109. Stored on that NM1,
    /// element 9.
    /// </summary>
    public const string SubscriberIdMissing = "SubscriberIdMissing";
}
