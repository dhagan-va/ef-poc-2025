namespace EdiConsole.Validation.CodeSets;

/// <summary>
/// The external code lists our SNIP 5 rules check values against. Meritain's 837P guide v2.0 lists no values for
/// these elements, so they come from the lists' owners, such as CMS.
/// </summary>
public interface ICodeSets
{
    /// <summary>Place-of-service codes, for CLM05-1 (when CLM05-2 = B) and SV105, such as 11 (Office).</summary>
    IReadOnlySet<string> PlacesOfService { get; }
}
