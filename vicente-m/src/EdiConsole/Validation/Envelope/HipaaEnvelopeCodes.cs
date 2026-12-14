namespace EdiConsole.Validation.Envelope;

/// <summary>
/// HIPAA's values for the envelope elements where the 837P guide narrows X12's code lists (SNIP 2). EdiFabric's own
/// lists are X12's: wider, or for ISA12, GS07 and GS08 empty, which lets anything pass.
/// </summary>
/// <remarks>
/// <para>
/// The official source is X12's TR3 005010X222A1, which X12 sells. These values are checked against a free payer guide
/// instead: the ISA/GS table of Meritain Health's 837P companion guide v2.0, pp. 3–4 (ISA05, ISA12, ISA15, GS01, GS07,
/// GS08). Its ISA07 allows only 30: that's Meritain narrowing the list further, a partner rule (SNIP 7). A payer's
/// guide can narrow HIPAA's lists but never widen them, so the guide proves these values are allowed, not that nothing
/// else is.
/// </para>
/// <para>
/// EdiFabric takes a list by the name of its code-list class, not by element: ISA05 and ISA07 both use
/// <c>X12_ID_I05</c>, so they share one list.
/// </para>
/// </remarks>
public static class HipaaEnvelopeCodes
{
    /// <summary>One code list: EdiFabric's key for it, the elements that use it, and HIPAA's values.</summary>
    public sealed record CodeList(string Key, string[] Elements, string[] Values);

    public static IReadOnlyList<CodeList> Lists { get; } =
    [
        new("X12_ID_I05", ["ISA05", "ISA07"], ["01", "14", "20", "27", "28", "29", "30", "33", "ZZ"]),  // ID qualifiers
        new("X12_ID_I11", ["ISA12"], ["00501"]),            // the envelope's version
        new("X12_ID_I14", ["ISA15"], ["P", "T"]),           // production or test; X12 also has I (information)
        new("X12_ID_479", ["GS01"], ["HC"]),                // health care claim
        new("X12_ID_G07", ["GS07"], ["X"]),                 // ASC X12
        new("X12_ID_G08", ["GS08"], ["005010X222A1"]),      // the 837P guide, version 5010
    ];

    /// <summary>The lists as EdiFabric's <c>ValidationSettings.DataElementCodesMap</c> takes them. A new map each time.</summary>
    public static Dictionary<string, List<string>> Map() =>
        Lists.ToDictionary(list => list.Key, list => list.Values.ToList());

    /// <summary>HIPAA's values for an element such as <c>ISA12</c>, or null when HIPAA doesn't narrow it.</summary>
    public static string[]? For(string element) =>
        Lists.FirstOrDefault(list => list.Elements.Contains(element))?.Values;
}
