using EdiFabric.Core.Model.Edi;
using EdiFabric.Core.Model.Edi.ErrorContexts;
using EdiFabric.Core.Model.Edi.X12;
using EdiFabric.Framework.Readers;
using EdiFabric.Templates.Hipaa5010;
using Microsoft.Extensions.Logging;

namespace EdiConsole.Parsing;

/// <summary>
/// <see cref="IEdiParser"/> on EdiFabric's <see cref="X12Reader"/>: reads a whole stream of X12 into a
/// <see cref="ParsedFile"/>, its envelope included. Only 837P is supported.
/// </summary>
/// <remarks>
/// <para>
/// Reading only, no validation: an 837P with parse errors (e.g. an unexpected segment) is still returned as a
/// transaction, because EdiFabric keeps those errors inside the message, where the validator turns them into
/// structured issues (segment, position, code). Reducing them to a string here would lose that detail.
/// </para>
/// <para>
/// The envelope (ISA, GS, GE, IEA) is kept, not judged: the envelope validator judges it, before any transaction set
/// is validated.
/// </para>
/// <para>
/// The license must be set before the first read (Program.cs does it at startup).
/// </para>
/// </remarks>
public sealed class EdiFabricParser(ILogger<EdiFabricParser> logger) : IEdiParser
{
    // EdiFabric finds the transaction classes (TS837P...) in this assembly, by each transaction set's ST01 and ST03:
    // the 275 sample's error asks for [Message(X12, 005010X215, 275)], its ST03 and ST01 (its GS08 is 008010).
    private const string TemplatesAssembly = "EdiFabric.Templates.Hipaa";

    public async Task<ParsedFile> ParseAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        // LeaveOpen: the stream belongs to the caller (IEdiFileSource.OpenReadAsync says the caller disposes it),
        // so disposing the reader must not close it.
        using var reader = new X12Reader(stream, TemplatesAssembly, new X12ReaderSettings { LeaveOpen = true });
        var file = new ParsedFileBuilder();

        // The reader returns one item at a time, in file order: ISA, GS, the transaction set(s), GE, IEA.
        // The builder puts each one where it belongs.
        while (await reader.ReadAsync(cancellationToken))       // an empty file returns nothing at all
        {
            logger.ItemRead(reader.Item?.GetType().Name ?? "null", ControlNumberOf(reader.Item));
            if (!file.Add(reader.Item))                          // kept as a problem, but the reader did something we didn't plan for
                logger.UnexpectedItem(reader.Item?.GetType().Name ?? "null");
        }

        return file.Build();
    }

    // For the log only: the control number that identifies an item, when it has one.
    private static string? ControlNumberOf(object? item) => item switch
    {
        ISA isa => isa.InterchangeControlNumber_13,                         // ISA13
        GS gs => gs.GroupControlNumber_6,                                   // GS06
        TS837P transaction => transaction.ST?.TransactionSetControlNumber_02, // ST02
        EdiMessage other => other.ErrorContext?.ControlNumber,
        ReaderErrorContext error => error.MessageErrorContext?.ControlNumber,
        GE ge => ge.GroupControlNumber_2,                                   // GE02
        IEA iea => iea.InterchangeControlNumber_2,                          // IEA02
        _ => null,
    };
}
