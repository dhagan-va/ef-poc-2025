using EdiConsole.Parsing;
using EdiFabric.Core.Model.Edi.X12;

namespace EdiConsole.Validation.Envelope;

/// <summary>
/// One interchange (ISA…IEA), as the envelope rules see it.
/// </summary>
/// <param name="Isa">Its header.</param>
/// <param name="Groups">Its functional groups, in file order.</param>
/// <param name="Iea">Its trailer, or null when the reader returned none.</param>
/// <param name="ReaderStoppedInside">
/// True when the reader stopped at an error before this interchange's end. Its IEA, if null, was then not read, which
/// doesn't mean it's missing from the file.
/// </param>
public sealed record InterchangeScope(ISA Isa, IReadOnlyList<ParsedGroup> Groups, IEA? Iea, bool ReaderStoppedInside);
