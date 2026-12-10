using EdiFabric.Core.Model.Edi.X12;

namespace EdiConsole.Parsing;

/// <summary>
/// One functional group (GS…GE): transaction sets of one kind, inside an interchange.
/// </summary>
/// <param name="Gs">The header: GS01 (the kind, HC for claims), GS06 (the control number), GS08 (the guide).</param>
/// <param name="Transactions">Its transaction sets, in file order.</param>
/// <param name="Ge">
/// The trailer (GE01 = the number of transaction sets, GE02 = GS06), or null when the reader returned none for this
/// group.
/// </param>
public sealed record ParsedGroup(GS Gs, IReadOnlyList<ParsedTransaction> Transactions, GE? Ge);
