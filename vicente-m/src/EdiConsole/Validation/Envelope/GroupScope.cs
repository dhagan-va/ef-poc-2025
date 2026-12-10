using EdiConsole.Parsing;
using EdiFabric.Core.Model.Edi.X12;

namespace EdiConsole.Validation.Envelope;

/// <summary>
/// One functional group (GS…GE), as the envelope rules see it, with a link to its interchange (<see cref="Parent"/>).
/// </summary>
/// <param name="Parent">The interchange the group is in.</param>
/// <param name="Gs">Its header.</param>
/// <param name="Transactions">Its transaction sets, in file order, including those that couldn't be read as 837Ps.</param>
/// <param name="Ge">Its trailer, or null when the reader returned none.</param>
/// <param name="ReaderStoppedInside">
/// True when the reader stopped at an error before this group's end. Its GE, if null, was then not read, which doesn't
/// mean it's missing from the file.
/// </param>
public sealed record GroupScope(
    InterchangeScope Parent,
    GS Gs,
    IReadOnlyList<ParsedTransaction> Transactions,
    GE? Ge,
    bool ReaderStoppedInside)
{
    /// <summary>The interchange the group is in: a shortcut to <see cref="Parent"/>.</summary>
    public InterchangeScope Interchange => Parent;
}
