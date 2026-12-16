namespace EdiConsole.Validation.Envelope;

/// <summary>
/// The envelope elements a partner profile can narrow (SNIP 7), and how its values reach EdiFabric's <c>Validate()</c>:
/// as code lists, added to HIPAA's (<see cref="HipaaEnvelopeCodes"/>) from SNIP 7.
/// </summary>
/// <remarks>
/// <para>
/// ISA07 is the exception: EdiFabric gives it the same list as ISA05 (<c>X12_ID_I05</c>), so narrowing that list would
/// narrow ISA05 too. <see cref="ReceiverQualifierRule"/> checks it instead.
/// </para>
/// <para>
/// ISA08 always has 15 characters, padded with spaces, and EdiFabric compares it padded, so its values are padded here.
/// </para>
/// </remarks>
public static class PartnerEnvelopeCodes
{
    /// <summary>The element <see cref="ReceiverQualifierRule"/> checks.</summary>
    public const string Isa07 = "ISA07";

    // EdiFabric's key for each element's list: elements whose list is their own.
    private static readonly Dictionary<string, string> Keys = new()
    {
        ["ISA01"] = "X12_ID_I01",                               // authorization information qualifier
        ["ISA03"] = "X12_ID_I03",                               // security information qualifier
        ["ISA08"] = "X12_ID_I07",                               // interchange receiver ID
        ["ISA11"] = "X12_ID_I65",                               // repetition separator
        ["ISA16"] = "X12_ID_I15",                               // component element separator
        ["GS03"] = "X12_ID_G03",                                // application receiver code
    };

    /// <summary>The elements a partner can list, in envelope order.</summary>
    public static IReadOnlyList<string> Elements { get; } =
        ["ISA01", "ISA03", Isa07, "ISA08", "ISA11", "ISA16", "GS03"];

    /// <summary>
    /// Adds the partner's lists to a code map such as <see cref="HipaaEnvelopeCodes.Map"/>. ISA07 isn't added.
    /// </summary>
    public static void AddTo(Dictionary<string, List<string>> map, IReadOnlyDictionary<string, string[]> partner)
    {
        foreach (var (element, values) in partner)
            if (Keys.TryGetValue(element, out var key))
                map[key] = [.. values.Select(value => element == "ISA08" ? value.PadRight(15) : value)];
    }

    /// <summary>
    /// The partner's values for an element <c>Validate()</c> checks against them, such as <c>ISA08</c>; null when the
    /// partner doesn't list it, and for ISA07.
    /// </summary>
    public static string[]? For(string element, IReadOnlyDictionary<string, string[]> partner) =>
        Keys.ContainsKey(element) && partner.TryGetValue(element, out var values) ? values : null;
}
