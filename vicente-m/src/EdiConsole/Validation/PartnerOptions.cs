using EdiConsole.Validation.Envelope;

namespace EdiConsole.Validation;

/// <summary>
/// The partner profile (SNIP 7): the values one trading partner's guide allows where HIPAA allows more. Settings
/// section "Partner".
/// </summary>
public sealed class PartnerOptions
{
    public const string SectionName = "Partner";

    /// <summary>
    /// The partner's values for envelope elements, by element, such as <c>"ISA07": ["30"]</c>. Checked from SNIP 7.
    /// Only the elements in <see cref="PartnerEnvelopeCodes.Elements"/> can be listed; empty, the partner narrows
    /// nothing.
    /// </summary>
    public Dictionary<string, string[]> Envelope { get; set; } = [];
}
