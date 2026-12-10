using EdiFabric.Templates.Hipaa5010;

namespace EdiConsole.Parsing;

/// <summary>
/// One transaction set (ST…SE) read from a file. Either Transaction or Problem is set, never both.
/// Its envelope is the <see cref="ParsedGroup"/> and the <see cref="ParsedInterchange"/> it sits in.
/// </summary>
/// <param name="TransactionSetControlNumber">ST02.</param>
/// <param name="Transaction">The 837P, or null when the transaction set couldn't be read as one.</param>
/// <param name="Problem">Why there's no transaction: a code to store (e.g. UnsupportedTransaction) and a message.</param>
public sealed record ParsedTransaction(
    string? TransactionSetControlNumber,
    TS837P? Transaction,
    ParseProblem? Problem);
