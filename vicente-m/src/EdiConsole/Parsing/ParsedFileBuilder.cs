using EdiFabric.Core.Model.Edi;
using EdiFabric.Core.Model.Edi.ErrorContexts;
using EdiFabric.Core.Model.Edi.X12;
using EdiFabric.Templates.Hipaa5010;

namespace EdiConsole.Parsing;

/// <summary>
/// Builds a <see cref="ParsedFile"/> from the items EdiFabric's reader returns, one at a time, in file order: ISA, GS,
/// the transaction sets, GE, IEA. Each item goes into the interchange or group that is open when it arrives.
/// </summary>
/// <remarks>
/// <para>
/// It judges nothing. A trailer the reader didn't return is left null: the next header, or the end of the file, closes
/// whatever is still open. An item with nowhere to go, such as a GE with no GS before it, becomes a problem instead
/// of being dropped.
/// </para>
/// <para>
/// It's separate from <see cref="EdiFabricParser"/> so that tests can feed it items built in memory: reading a file
/// costs an EdiFabric operation, building one from items doesn't.
/// </para>
/// </remarks>
public sealed class ParsedFileBuilder
{
    private readonly List<ParsedInterchange> _interchanges = [];
    private readonly List<ParseProblem> _problems = [];
    private bool _readToEnd = true;

    // The interchange and the group open right now, with what each holds so far. Null when none is open.
    private ISA? _isa;
    private List<ParsedGroup> _groups = [];
    private GS? _gs;
    private List<ParsedTransaction> _transactions = [];

    /// <summary>
    /// Adds the reader's next item. Returns false for a type of item it has no case for; that item is kept as an
    /// <see cref="ParseProblem.UnexpectedItem"/> problem.
    /// </summary>
    public bool Add(object? item)
    {
        // Order matters: a switch takes the first matching case, and a TS837P is also an EdiMessage,
        // so the specific case must come before the general one (the compiler rejects it otherwise).
        switch (item)
        {
            case ISA isa:                                   // a new interchange: one still open has no IEA
                CloseInterchange(iea: null);
                _isa = isa;
                break;

            case GS gs when _isa is null:
                NowhereToGo($"GS {gs.GroupControlNumber_6} has no ISA before it.");
                break;

            case GS gs:                                     // a new group: one still open has no GE
                CloseGroup(ge: null);
                _gs = gs;
                break;

            case TS837P transaction:                        // what we support, with or without parse errors
                AddTransaction(new ParsedTransaction(
                    transaction.ST?.TransactionSetControlNumber_02,
                    transaction,
                    Problem: null));
                break;

            case EdiMessage other:                          // any other transaction set, e.g. a TS837I
                AddTransaction(new ParsedTransaction(
                    other.ErrorContext?.ControlNumber,
                    Transaction: null,
                    new ParseProblem(
                        ParseProblem.UnsupportedTransaction,
                        $"Unsupported transaction {other.GetType().Name} ({other.Version}): only 837P (005010X222A1) is ingested.")));
                break;

            case ReaderErrorContext error:                  // the reader returns nothing after its first error
                _readToEnd = false;
                var unreadable = new ParseProblem(
                    ParseProblem.Unreadable,
                    $"{error.ReaderErrorCode}: {error.Message}");   // EdiFabric's own code, e.g. InvalidSpecOrAssembly
                if (error.MessageErrorContext is { } message)       // about one transaction set, e.g. a 275 (no template)
                    AddTransaction(new ParsedTransaction(message.ControlNumber, Transaction: null, unreadable));
                else                                                // about the file, e.g. "ISA was not found."
                    _problems.Add(unreadable);
                break;

            case GE ge when _gs is null:
                NowhereToGo($"GE {ge.GroupControlNumber_2} has no GS before it.");
                break;

            case GE ge:
                CloseGroup(ge);
                break;

            case IEA iea when _isa is null:
                NowhereToGo($"IEA {iea.InterchangeControlNumber_2} has no ISA before it.");
                break;

            case IEA iea:
                CloseInterchange(iea);
                break;

            default:                                        // anything else: kept visibly, never ignored silently
                _problems.Add(new ParseProblem(
                    ParseProblem.UnexpectedItem,
                    $"Unexpected item from the reader: {item?.GetType().Name ?? "null"}."));
                return false;
        }

        return true;
    }

    /// <summary>The file, once the reader has returned its last item. Whatever is still open is closed without its trailer.</summary>
    public ParsedFile Build()
    {
        CloseInterchange(iea: null);
        return new ParsedFile([.. _interchanges], [.. _problems], _readToEnd);
    }

    private void AddTransaction(ParsedTransaction transaction)
    {
        if (_gs is not null)
        {
            _transactions.Add(transaction);
            return;
        }

        // A safety net: the reader itself refuses a transaction set with no GS before it ("GS was not found.").
        NowhereToGo($"Transaction set {transaction.TransactionSetControlNumber} has no GS before it.");
        if (transaction.Problem is { } problem)
            _problems.Add(problem);
    }

    private void NowhereToGo(string message) => _problems.Add(new ParseProblem(ParseProblem.UnexpectedItem, message));

    private void CloseGroup(GE? ge)
    {
        if (_gs is null)
            return;
        _groups.Add(new ParsedGroup(_gs, _transactions, ge));
        _gs = null;
        _transactions = [];
    }

    private void CloseInterchange(IEA? iea)
    {
        if (_isa is null)
            return;
        CloseGroup(ge: null);                               // a group still open has no GE
        _interchanges.Add(new ParsedInterchange(_isa, _groups, iea));
        _isa = null;
        _groups = [];
    }
}
