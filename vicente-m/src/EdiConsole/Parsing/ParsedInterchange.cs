using EdiFabric.Core.Model.Edi.X12;

namespace EdiConsole.Parsing;

/// <summary>
/// One interchange (ISA…IEA): the envelope of one transmission, from one sender to one receiver.
/// </summary>
/// <param name="Isa">The header: sender and receiver, ISA13 (the control number) and ISA15 (test or production).</param>
/// <param name="Groups">Its functional groups, in file order.</param>
/// <param name="Iea">
/// The trailer (IEA01 = the number of groups, IEA02 = ISA13), or null when the reader returned none for this
/// interchange.
/// </param>
public sealed record ParsedInterchange(ISA Isa, IReadOnlyList<ParsedGroup> Groups, IEA? Iea);
