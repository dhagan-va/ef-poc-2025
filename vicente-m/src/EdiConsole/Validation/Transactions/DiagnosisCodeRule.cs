using EdiConsole.Domain.Tracking;
using EdiConsole.Validation.CodeSets;
using EdiFabric.Templates.Hipaa5010;

namespace EdiConsole.Validation.Transactions;

/// <summary>
/// SNIP 5: a claim's ICD-10-CM diagnoses (2300 HI, HI01-2 to HI12-2) are on the ICD-10-CM code list
/// (<see cref="ICodeSets.Diagnoses"/>).
/// </summary>
/// <remarks>
/// <para>
/// <c>IsValid</c> checks only the length, 1 to 30 characters, even at SNIP 4: it accepts J0290, i10 or I10.9. It checks
/// each qualifier against its list: ABK or BK in HI01, ABF or BF in HI02 to HI12.
/// </para>
/// <para>
/// Sources: Meritain's 837P Companion Guide v2.0 marks HI required, with HI01 required (ABK or BK), HI02 to HI12
/// situational (ABF or BF), and each code 1 to 30 long (pp. 27–30). That ABK and ABF mean ICD-10-CM, and BK and BF
/// ICD-9-CM, is HIPAA's 837P guide (005010X222A1), which Meritain's guide doesn't print. The codes are CMS's ICD-10-CM
/// files, as CodeSets/icd-10-cm.txt says.
/// </para>
/// <para>
/// It checks one value against a list, so the gate doesn't skip it. Each condition in <see cref="Check"/> says what it
/// leaves to <c>IsValid</c>, and names the test in DiagnosisCodeRuleTests that shows it.
/// </para>
/// </remarks>
/// <param name="codeSets">The code lists, read once for the run.</param>
public sealed class DiagnosisCodeRule(ICodeSets codeSets) : IValidationRule<ClaimScope>
{
    private const string NotOnTheList = "isn't on the ICD-10-CM code list.";

    public byte? SnipLevel => 5;

    public bool SkipOnStructuralError => false;

    public IEnumerable<ValidationIssue> Check(ClaimScope scope)
    {
        // Guard: the claim has its diagnoses (2300 HI).
        // - no HI: IsValid reports it (RequiredSegmentMissing).
        // Test: A_claim_without_diagnoses_is_reported_once_by_IsValid
        if (scope.Loop.AllHI?.HI_HealthCareDiagnosisCode is not { } hi)
            yield break;

        var first = hi.HealthCareCodeInformation_01;
        (string? Qualifier, string? Code)[] diagnoses =
        [
            (first?.CodeListQualifierCode_01, first?.IndustryCode_02),
            Other(hi.HealthCareCodeInformation_02), Other(hi.HealthCareCodeInformation_03),
            Other(hi.HealthCareCodeInformation_04), Other(hi.HealthCareCodeInformation_05),
            Other(hi.HealthCareCodeInformation_06), Other(hi.HealthCareCodeInformation_07),
            Other(hi.HealthCareCodeInformation_08), Other(hi.HealthCareCodeInformation_09),
            Other(hi.HealthCareCodeInformation_10), Other(hi.HealthCareCodeInformation_11),
            Other(hi.HealthCareCodeInformation_12),
        ];

        for (var i = 0; i < diagnoses.Length; i++)
        {
            var (qualifier, code) = diagnoses[i];

            // Guard: the code is ICD-10-CM: ABK in HI01, ABF in HI02 to HI12.
            // - BK or BF: not judged: an ICD-9-CM code, which our lists don't hold.
            // - another qualifier, such as ABF in HI01: IsValid reports it (InvalidCodeValue).
            // - an empty position: not an error: a claim may have one diagnosis.
            // Test: Only_ICD_10_CM_codes_are_judged
            if (qualifier != (i == 0 ? "ABK" : "ABF"))
                continue;

            // Finding: a code of 1 to 30 characters that isn't on the list. IsValid accepts it: it checks only the
            // length.
            // - an empty code: IsValid reports it (RequiredDataElementMissing).
            // - a longer one: IsValid reports it (DataElementTooLong).
            // Test: Each_diagnosis_off_the_list_is_reported_once
            if (code is { Length: >= 1 and <= 30 } && !codeSets.Diagnoses.Contains(code))
                yield return scope.Issue(hi, i + 1, TransactionCodes.UnknownDiagnosisCode, $"{code} {NotOnTheList}",
                    component: 2);
        }
    }

    // HI02 to HI12 share one type, and HI01 has its own.
    private static (string?, string?) Other(C022_HealthCareCodeInformation_4? diagnosis) =>
        (diagnosis?.CodeListQualifierCode_01, diagnosis?.IndustryCode_02);
}
