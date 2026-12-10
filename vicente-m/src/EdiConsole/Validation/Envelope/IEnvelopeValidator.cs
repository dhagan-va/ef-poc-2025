using EdiConsole.Domain.Tracking;
using EdiConsole.Parsing;

namespace EdiConsole.Validation.Envelope;

/// <summary>
/// Judges a file's envelope (ISA, GS, GE, IEA), before any of its transaction sets is validated.
/// </summary>
public interface IEnvelopeValidator
{
    /// <summary>
    /// Every envelope issue in the file, at <paramref name="snipLevel"/>. An empty list means the envelope is fine.
    /// </summary>
    IReadOnlyList<ValidationIssue> Validate(ParsedFile file, byte snipLevel);
}
