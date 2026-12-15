using EdiConsole.Domain.Tracking;
using EdiConsole.Validation.CodeSets;

namespace EdiConsole.Validation.Transactions;

/// <summary>
/// SNIP 5: a service line's HCPCS procedure code (SV101-2, when SV101-1 = HC) is on the HCPCS code list
/// (<see cref="ICodeSets.Procedures"/>).
/// </summary>
/// <remarks>
/// <para>
/// <c>IsValid</c> checks only the length, 1 to 48 characters, even at SNIP 4: it accepts 99999 or A1. It checks SV101-1
/// against its list (ER, HC, IV, WK).
/// </para>
/// <para>
/// Sources: Meritain's 837P Companion Guide v2.0 marks SV101-1 required (ER, HC, IV, WK) and SV101-2 required, 1 to 48
/// long (p. 50). That HC means HCPCS, CPT included, is HIPAA's 837P guide (005010X222A1), which Meritain's guide
/// doesn't print. The codes are from CMS's Physician Fee Schedule files, as CodeSets/hcpcs.txt says.
/// </para>
/// <para>
/// It checks one value against a list, so the gate doesn't skip it. Each condition in <see cref="Check"/> says what it
/// leaves to <c>IsValid</c>, and names the test in ProcedureCodeRuleTests that shows it.
/// </para>
/// </remarks>
/// <param name="codeSets">The code lists, read once for the run.</param>
public sealed class ProcedureCodeRule(ICodeSets codeSets) : IValidationRule<ServiceLineScope>
{
    private const string NotOnTheList = "isn't on the HCPCS code list.";

    public byte? SnipLevel => 5;

    public bool SkipOnStructuralError => false;

    public IEnumerable<ValidationIssue> Check(ServiceLineScope scope)
    {
        // Guard: the line has an HCPCS procedure code (SV1, with SV101-1 = HC).
        // - no SV1: IsValid reports it (RequiredSegmentMissing).
        // - no SV101: IsValid reports it (RequiredDataElementMissing).
        // - SV101-1 ER, IV or WK: not judged: a code from another list, which our lists don't hold.
        // - another SV101-1: IsValid reports it (InvalidCodeValue).
        // Test: Only_HCPCS_codes_are_judged
        if (scope.Loop.SV1_ProfessionalService is not
            { CompositeMedicalProcedureIdentifier_01: { ProductorServiceIDQualifier_01: "HC" } sv101 } sv1)
            yield break;

        // Finding: an SV101-2 of 1 to 48 characters that isn't on the list. IsValid accepts it: it checks only the
        // length.
        // - an empty SV101-2: IsValid reports it (RequiredDataElementMissing).
        // - a longer one: IsValid reports it (DataElementTooLong).
        // Test: Each_procedure_off_the_list_is_reported_once
        if (sv101.ProcedureCode_02 is { Length: >= 1 and <= 48 } code && !codeSets.Procedures.Contains(code))
            yield return scope.Issue(sv1, 1, TransactionCodes.UnknownProcedureCode, $"{code} {NotOnTheList}",
                component: 2);
    }
}
