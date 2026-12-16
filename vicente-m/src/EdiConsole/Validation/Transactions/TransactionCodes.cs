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

    /// <summary>
    /// A service line's diagnosis pointer (SV107-1 to SV107-4) points to a diagnosis its claim doesn't have: 0 or
    /// less, above 12, or a position of the claim's HI with no code. Stored on that SV1, element 7; the component is
    /// in the message (SV107-2).
    /// </summary>
    public const string InvalidDiagnosisPointer = "InvalidDiagnosisPointer";

    /// <summary>
    /// A place of service isn't on the place-of-service code list: a claim's CLM05-1 (when CLM05-2 = B) or a line's
    /// SV105. Stored on that CLM, element 5 (the message says CLM05-1), or on that SV1, element 5.
    /// </summary>
    public const string UnknownPlaceOfServiceCode = "UnknownPlaceOfServiceCode";

    /// <summary>
    /// A claim's ICD-10-CM diagnosis (HI01-2 when HI01-1 = ABK, or HI02-2 to HI12-2 when their qualifier is ABF) isn't
    /// on the ICD-10-CM code list. Stored on that HI, element 1 to 12; the component is in the message (HI02-2).
    /// </summary>
    public const string UnknownDiagnosisCode = "UnknownDiagnosisCode";

    /// <summary>
    /// A service line's HCPCS procedure code (SV101-2, when SV101-1 = HC) isn't on the HCPCS code list. Stored on that
    /// SV1, element 1; the component is in the message (SV101-2).
    /// </summary>
    public const string UnknownProcedureCode = "UnknownProcedureCode";

    /// <summary>
    /// The billing provider has no NPI: neither 2010AA NM108 nor NM109. A policy of ours, not a SNIP check
    /// (<c>Ingestion:RequireBillingNpi</c>), from SNIP 3. Stored on that NM1, element 9.
    /// </summary>
    public const string BillingProviderNpiMissing = "BillingProviderNpiMissing";
}
