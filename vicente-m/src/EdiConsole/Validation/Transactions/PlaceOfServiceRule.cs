using EdiConsole.Domain.Tracking;
using EdiConsole.Validation.CodeSets;

namespace EdiConsole.Validation.Transactions;

/// <summary>
/// SNIP 5: a claim's place of service (CLM05-1, when CLM05-2 = B) and a line's (SV105) are on the place-of-service code
/// list (<see cref="ICodeSets.PlacesOfService"/>).
/// </summary>
/// <remarks>
/// <para>
/// <c>IsValid</c> checks only the length, 1 or 2 characters, even at SNIP 4: it accepts 99, A1 or 1. It checks CLM05-2
/// against its list (B is the only value).
/// </para>
/// <para>
/// Sources: Meritain's 837P Companion Guide v2.0 marks CLM05-1 required, 1 or 2 long, with no values listed, and
/// CLM05-2 required, B only (p. 17); and SV105 situational, 1 or 2 long (p. 51). The codes are CMS's Place of Service
/// Code Set, as CodeSets/place-of-service.txt says.
/// </para>
/// <para>
/// It checks one value against a list, so the gate doesn't skip it: a code is right or wrong whatever else is broken.
/// Each condition in the two <c>Check</c> methods says what it leaves to <c>IsValid</c>, and names the test in
/// PlaceOfServiceRuleTests that shows it.
/// </para>
/// </remarks>
/// <param name="codeSets">The code lists, read once for the run.</param>
public sealed class PlaceOfServiceRule(ICodeSets codeSets)
    : IValidationRule<ClaimScope>, IValidationRule<ServiceLineScope>
{
    private const string NotOnTheList = "isn't on the place-of-service code list.";

    public byte? SnipLevel => 5;

    public bool SkipOnStructuralError => false;

    public IEnumerable<ValidationIssue> Check(ClaimScope scope)
    {
        // Guard: CLM05-1 is a place of service (CLM05-2 = B).
        // - no CLM, or no CLM05: IsValid reports it (RequiredSegmentMissing, RequiredDataElementMissing).
        // - CLM05-2 other than B: IsValid reports it (InvalidCodeValue).
        // Test: Only_a_claim_place_of_service_is_judged
        if (scope.Loop.CLM_ClaimInformation is not
            { HealthCareServiceLocationInformation_05: { FacilityCodeQualifier_02: "B" } clm05 } clm)
            yield break;

        // Finding: a CLM05-1 of 1 or 2 characters that isn't on the list. IsValid accepts it: it checks only the
        // length.
        // - an empty CLM05-1: IsValid reports it (RequiredDataElementMissing).
        // - a longer one, such as 123: IsValid reports it (DataElementTooLong).
        // Test: Each_claim_place_of_service_off_the_list_is_reported_once
        if (IsOffTheList(clm05.FacilityTypeCode_01))
            yield return scope.Issue(clm, 5, TransactionCodes.UnknownPlaceOfServiceCode,
                $"{clm05.FacilityTypeCode_01} {NotOnTheList}", component: 1);
    }

    public IEnumerable<ValidationIssue> Check(ServiceLineScope scope)
    {
        // Guard: the line has its own place of service (SV1, with SV105).
        // - no SV1: IsValid reports it (RequiredSegmentMissing).
        // - no SV105: not an error: the claim's (CLM05-1) applies to the line.
        // Test: Each_line_place_of_service_off_the_list_is_reported_once
        if (scope.Loop.SV1_ProfessionalService is not { PlaceofServiceCode_05: { } sv105 } sv1)
            yield break;

        // Finding: an SV105 of 1 or 2 characters that isn't on the list. IsValid accepts it: it checks only the length.
        // - a longer one, such as 123: IsValid reports it (DataElementTooLong).
        // Test: Each_line_place_of_service_off_the_list_is_reported_once
        if (IsOffTheList(sv105))
            yield return scope.Issue(sv1, 5, TransactionCodes.UnknownPlaceOfServiceCode, $"{sv105} {NotOnTheList}");
    }

    // A code IsValid accepts, 1 or 2 characters long, that isn't on the list. Anything else is IsValid's to report.
    private bool IsOffTheList(string? code) =>
        code is { Length: 1 or 2 } && !codeSets.PlacesOfService.Contains(code);
}
