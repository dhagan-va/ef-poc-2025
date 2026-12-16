using EdiConsole.Domain.Tracking;
using EdiFabric.Core.ErrorCodes;
using EdiFabric.Core.Model.Edi;
using EdiFabric.Core.Model.Edi.ErrorContexts;

namespace EdiConsole.Validation.Envelope;

/// <summary>
/// One envelope segment on its own, through EdiFabric's <c>Validate()</c>. SNIP 1: every element is present, has the
/// right length and type (a number, a date, a time), and holds a code from X12's list. From SNIP 2, HIPAA's lists
/// replace X12's where HIPAA narrows them (<see cref="HipaaEnvelopeCodes"/>). From SNIP 7, the partner's lists are
/// added (<see cref="PartnerEnvelopeCodes"/>).
/// </summary>
/// <remarks>
/// <para>
/// It sees one segment at a time, so comparing segments (IEA02 = ISA13, …) is left to our rules.
/// </para>
/// <para>
/// Each call gets new <see cref="ValidationSettings"/>. <c>GS.Validate()</c> writes the date format it takes from GS08
/// (<c>yyyyMMdd</c>) into the settings it receives; an ISA checked with those settings fails every valid ISA09, which
/// has 6 digits.
/// </para>
/// <para>
/// <c>Validate()</c> costs no EdiFabric operation: only creating a reader does.
/// </para>
/// </remarks>
public static class EnvelopeSegmentCheck
{
    /// <param name="segment">An ISA, GS, GE or IEA.</param>
    /// <param name="where">The end of each message, naming the interchange (and the group), e.g. "Interchange 000000101."</param>
    /// <param name="snipLevel">From 2, HIPAA's code lists apply; from 7, the partner's too.</param>
    /// <param name="partner">The partner's values, by element (<c>Partner:Envelope</c>).</param>
    public static IEnumerable<ValidationIssue> Run(
        ControlSegment segment, string where, byte snipLevel, IReadOnlyDictionary<string, string[]> partner)
    {
        var settings = new ValidationSettings();
        if (snipLevel >= 2)
        {
            var map = HipaaEnvelopeCodes.Map();
            if (snipLevel >= 7)
                PartnerEnvelopeCodes.AddTo(map, partner);
            settings.DataElementCodesMap = map;
        }

        foreach (var error in segment.Validate(settings))
        {
            // About the segment as a whole. None seen so far: Validate() reports its findings on elements.
            foreach (var code in error.Codes)
            {
                yield return new ValidationIssue
                {
                    Segment = error.Name,
                    Code = code.ToString(),
                    Message = $"{error.Name}: {code}. {where}",
                };
            }

            // One row per element, e.g. GS04 (data element 373): InvalidDate.
            foreach (var element in error.Errors)
            {
                var location = $"{error.Name}{element.Position:00}";          // envelope elements have no components
                var detail = Detail(location, element, snipLevel, partner);
                yield return new ValidationIssue
                {
                    Segment = error.Name,
                    ElementPosition = element.Position,
                    Code = element.Code.ToString(),
                    Message = $"{location} (data element {element.Name}): {detail} {where}",
                };
            }
        }
    }

    /// <summary>A value off a list, saying whose list it is and what it allows: "ZZ isn't allowed: the partner's guide
    /// allows 30."</summary>
    public static string NotAllowed(string? value, string whose, string[] allowed) =>
        $"{value} isn't allowed: {whose} allows {OneOf(allowed)}.";

    // EdiFabric's own words, except for a value outside our lists: "Invalid EDI code 16 ." doesn't say what's allowed.
    private static string Detail(
        string location, DataElementErrorContext element, byte snipLevel, IReadOnlyDictionary<string, string[]> partner)
    {
        if (element.Code == DataElementErrorCode.InvalidCodeValue)
        {
            var value = element.Value?.TrimEnd();                       // ISA08 comes padded to 15
            if (snipLevel >= 7 && PartnerEnvelopeCodes.For(location, partner) is { } partnerValues)
                return NotAllowed(value, "the partner's guide", partnerValues);
            if (snipLevel >= 2 && HipaaEnvelopeCodes.For(location) is { } allowed)
                return NotAllowed(value, "HIPAA's 837P guide", allowed);
        }

        var message = string.IsNullOrWhiteSpace(element.Message) ? element.Code.ToString() : element.Message.Trim();
        return message.EndsWith('.') ? message : message + ".";
    }

    // "00501", "P or T", "01, 14, … or ZZ".
    private static string OneOf(string[] values) =>
        values.Length == 1 ? values[0] : $"{string.Join(", ", values[..^1])} or {values[^1]}";
}
