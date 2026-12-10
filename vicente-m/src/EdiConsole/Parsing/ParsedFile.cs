namespace EdiConsole.Parsing;

/// <summary>
/// One file as EdiFabric's reader returned it, nested the way X12 nests it: interchanges (ISA…IEA) hold functional
/// groups (GS…GE), which hold transaction sets (ST…SE). Read, not judged: nothing here has been validated.
/// </summary>
/// <param name="Interchanges">In file order. Empty for an empty file, and when the reader found no ISA.</param>
/// <param name="Problems">
/// What went wrong outside any transaction set: the reader's error when it couldn't read the envelope (for example
/// "ISA was not found."), or an item with nowhere to go (for example a GE with no GS before it).
/// </param>
/// <param name="ReadToEnd">
/// False when the reader stopped at an error. It stops at its first one, so nothing after it was read: a GE or an IEA
/// missing here may still be in the file.
/// </param>
public sealed record ParsedFile(
    IReadOnlyList<ParsedInterchange> Interchanges,
    IReadOnlyList<ParseProblem> Problems,
    bool ReadToEnd)
{
    /// <summary>Every transaction set in the file, in file order.</summary>
    public IEnumerable<ParsedTransaction> Transactions =>
        Interchanges.SelectMany(interchange => interchange.Groups).SelectMany(group => group.Transactions);
}
