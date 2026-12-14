using System.Globalization;
using System.Text.RegularExpressions;
using EdiConsole.Domain.Tracking;

namespace EdiConsole.Validation.Transactions;

/// <summary>
/// SNIP 4: each diagnosis pointer of a service line (SV107-1 to SV107-4) points to a diagnosis its claim has (2300 HI,
/// HI01–HI12).
/// </summary>
/// <remarks>
/// <para>
/// A pointer is a position in the claim's HI: 1 for HI01, up to 12 for HI12. <c>IsValid</c> checks only that it's a
/// number of 1 or 2 digits, even at SNIP 4, so a line pointing to diagnosis 3 of a claim with two passes it.
/// </para>
/// <para>
/// Sources: Meritain's 837P Companion Guide v2.0 marks SV107-1 required and SV107-2 to SV107-4 situational, each 1 or 2
/// long (p. 51), and the HI segment required, with HI01 required (p. 27). That a pointer is a position in the HI is
/// HIPAA's 837P guide (005010X222A1), which Meritain's guide doesn't print.
/// </para>
/// <para>
/// It compares a line with its claim, so the gate skips it when <c>IsValid</c> finds a structural error: a line may
/// then sit under the wrong claim. Each condition in <see cref="Check"/> says what it leaves to <c>IsValid</c>, and
/// names the test in DiagnosisPointerRuleTests that shows it.
/// </para>
/// </remarks>
public sealed partial class DiagnosisPointerRule : IValidationRule<ServiceLineScope>
{
    private const string MissingHi = "2300 HI";                 // IsValid's label for a claim with no HI

    public byte? SnipLevel => 4;

    public IEnumerable<ValidationIssue> Check(ServiceLineScope scope)
    {
        // Guard: the line has its pointers (SV1, with SV107).
        // - no SV1: IsValid reports it (RequiredSegmentMissing).
        // - no SV107: IsValid reports it (RequiredDataElementMissing).
        // Test: A_line_without_its_pointers_is_reported_once_by_IsValid
        if (scope.Loop.SV1_ProfessionalService is not { CompositeDiagnosisCodePointer_07: { } sv107 } sv1)
            yield break;

        // Guard: the claim has its diagnoses (2300 HI), or IsValid didn't report them missing. Then every pointer is
        // reported, so a missing HI is never silent.
        // - no HI, which IsValid reported: IsValid reports it once (RequiredSegmentMissing). A row for each pointer
        //   would repeat it.
        // Tests: A_claim_without_diagnoses_is_reported_once_by_IsValid; for an HI IsValid didn't report,
        // Without_an_HI_IsValid_reported_every_pointer_is_reported
        var hi = scope.Claim.Loop.AllHI?.HI_HealthCareDiagnosisCode;
        if (hi is null && scope.Transaction.ReportedMissing.Contains(MissingHi))
            yield break;

        // Finding: a pointer to a diagnosis the claim doesn't have: 0 or less, above 12, or a position of the HI with
        // no code. IsValid accepts it: it checks only that the pointer is a number of 1 or 2 digits.
        // - a pointer that isn't such a number, such as A, +3 or 123: IsValid reports it
        //   (InvalidCharacterInDataElement, DataElementTooLong).
        // - an empty SV107-1: IsValid reports it (RequiredDataElementMissing).
        // - an empty SV107-2 to SV107-4: not an error: a line may point to one diagnosis.
        // Test: Each_wrong_pointer_is_reported_once
        object?[] diagnoses =
        [
            hi?.HealthCareCodeInformation_01, hi?.HealthCareCodeInformation_02, hi?.HealthCareCodeInformation_03,
            hi?.HealthCareCodeInformation_04, hi?.HealthCareCodeInformation_05, hi?.HealthCareCodeInformation_06,
            hi?.HealthCareCodeInformation_07, hi?.HealthCareCodeInformation_08, hi?.HealthCareCodeInformation_09,
            hi?.HealthCareCodeInformation_10, hi?.HealthCareCodeInformation_11, hi?.HealthCareCodeInformation_12,
        ];
        string?[] pointers =
        [
            sv107.DiagnosisCodePointer_01, sv107.DiagnosisCodePointer_02,
            sv107.DiagnosisCodePointer_03, sv107.DiagnosisCodePointer_04,
        ];

        for (var i = 0; i < pointers.Length; i++)
            if (Number(pointers[i]) is { } n && (n is < 1 or > 12 || diagnoses[n - 1] is null))
                yield return scope.Issue(sv1, 7, TransactionCodes.InvalidDiagnosisPointer,
                    $"points to diagnosis {n}, which the claim doesn't have.", component: i + 1);
    }

    // A pointer as IsValid accepts it: 1 or 2 digits, after an optional minus sign, which it doesn't count. Null for
    // anything else, which is IsValid's to report, or for an empty pointer.
    private static int? Number(string? pointer) => pointer is not null && PointerFormat().IsMatch(pointer)
        ? int.Parse(pointer, CultureInfo.InvariantCulture)
        : null;

    [GeneratedRegex("^-?[0-9]{1,2}$")]
    private static partial Regex PointerFormat();
}
