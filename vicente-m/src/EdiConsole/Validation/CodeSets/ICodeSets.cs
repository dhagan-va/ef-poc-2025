namespace EdiConsole.Validation.CodeSets;

/// <summary>
/// The external code lists our SNIP 5 rules check values against. Meritain's 837P guide v2.0 lists no values for
/// these elements, so they come from the lists' owners, such as CMS.
/// </summary>
public interface ICodeSets
{
    /// <summary>Place-of-service codes, for CLM05-1 (when CLM05-2 = B) and SV105, such as 11 (Office).</summary>
    IReadOnlySet<string> PlacesOfService { get; }

    /// <summary>
    /// ICD-10-CM diagnosis codes, for HI01-2 (when HI01-1 = ABK) to HI12-2 (when HI12-1 = ABF), such as I10. Written as
    /// X12 sends them: without the decimal point.
    /// </summary>
    IReadOnlySet<string> Diagnoses { get; }

    /// <summary>HCPCS procedure codes, CPT's included, for SV101-2 (when SV101-1 = HC), such as 99213.</summary>
    IReadOnlySet<string> Procedures { get; }
}
