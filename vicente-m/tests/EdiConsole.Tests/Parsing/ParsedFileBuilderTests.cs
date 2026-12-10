using EdiConsole.Parsing;
using EdiFabric.Core.ErrorCodes;
using EdiFabric.Core.Model.Edi.ErrorContexts;
using EdiFabric.Core.Model.Edi.X12;
using EdiFabric.Templates.Hipaa5010;

namespace EdiConsole.Tests.Parsing;

/// <summary>
/// How the reader's items, in file order, become a <see cref="ParsedFile"/>. Every item is built in memory, as the
/// reader would return it, so these tests read no file and spend no EdiFabric operation.
/// </summary>
public sealed class ParsedFileBuilderTests
{
    [Fact]
    public void Puts_each_transaction_set_in_its_group_and_each_group_in_its_interchange()
    {
        ISA isa = Isa("000000101");
        GS gs = Gs("101");
        TS837P first = Ts837P("0001"), second = Ts837P("0002");
        GE ge = Ge("101");
        IEA iea = Iea("000000101");

        var file = Build(isa, gs, first, second, ge, iea);

        var interchange = Assert.Single(file.Interchanges);
        Assert.Same(isa, interchange.Isa);
        Assert.Same(iea, interchange.Iea);
        var group = Assert.Single(interchange.Groups);
        Assert.Same(gs, group.Gs);
        Assert.Same(ge, group.Ge);
        Assert.Equal([first, second], group.Transactions.Select(t => t.Transaction));
        Assert.Equal(["0001", "0002"], group.Transactions.Select(t => t.TransactionSetControlNumber));
        Assert.Empty(file.Problems);
        Assert.True(file.ReadToEnd);
    }

    [Fact]
    public void Keeps_several_interchanges_and_groups_in_file_order()
    {
        var file = Build(
            Isa("000000001"), Gs("1"), Ts837P("0001"), Ge("1"), Gs("2"), Ts837P("0002"), Ge("2"), Iea("000000001"),
            Isa("000000002"), Gs("3"), Ts837P("0003"), Ge("3"), Iea("000000002"));

        Assert.Equal(["000000001", "000000002"], file.Interchanges.Select(i => i.Isa.InterchangeControlNumber_13));
        Assert.Equal(["1", "2"], file.Interchanges[0].Groups.Select(g => g.Gs.GroupControlNumber_6));
        Assert.Equal(["3"], file.Interchanges[1].Groups.Select(g => g.Gs.GroupControlNumber_6));
        Assert.Equal(["0001", "0002", "0003"], file.Transactions.Select(t => t.TransactionSetControlNumber));
    }

    [Fact]
    public void Leaves_a_trailer_the_reader_didnt_return_null()
    {
        // The next header, or the end of the file, closes whatever is still open.
        var file = Build(
            Isa("000000001"), Gs("1"), Ts837P("0001"),          // no GE: closed by the next GS
            Gs("2"), Ts837P("0002"), Ge("2"),                    // no IEA: closed by the next ISA
            Isa("000000002"), Gs("3"), Ts837P("0003"));          // no GE, no IEA: closed by the end of the file

        Assert.Equal([null, "2"], file.Interchanges[0].Groups.Select(g => g.Ge?.GroupControlNumber_2));
        Assert.Null(file.Interchanges[0].Iea);
        Assert.Null(Assert.Single(file.Interchanges[1].Groups).Ge);
        Assert.Null(file.Interchanges[1].Iea);
        Assert.Equal(3, file.Transactions.Count());
        Assert.Empty(file.Problems);
    }

    [Fact]
    public void Keeps_an_item_with_nowhere_to_go_as_a_problem()
    {
        // No ISA, so the GS has no interchange to go in; no GS, so the GE and the transaction set have no group.
        var file = Build(Gs("1"), Ge("1"), Iea("000000001"), Ts837P("0001"));

        Assert.Empty(file.Interchanges);
        Assert.All(file.Problems, problem => Assert.Equal(ParseProblem.UnexpectedItem, problem.Code));
        Assert.Equal(
            [
                "GS 1 has no ISA before it.",
                "GE 1 has no GS before it.",
                "IEA 000000001 has no ISA before it.",
                "Transaction set 0001 has no GS before it.",
            ],
            file.Problems.Select(problem => problem.Message));
    }

    [Fact]
    public void Keeps_another_kind_of_transaction_set_as_unsupported()
    {
        var ts837I = new TS837I { ErrorContext = new MessageErrorContext("837", "987654", "005010", "X223A2", "") };

        var file = Build(Isa("000000101"), Gs("101"), ts837I, Ge("101"), Iea("000000101"));

        var transaction = Assert.Single(file.Transactions);
        Assert.Equal("987654", transaction.TransactionSetControlNumber);
        Assert.Null(transaction.Transaction);
        Assert.Equal(ParseProblem.UnsupportedTransaction, transaction.Problem?.Code);
        Assert.True(file.ReadToEnd);
    }

    [Fact]
    public void Keeps_a_reader_error_about_a_transaction_set_in_its_group()
    {
        // As in the 275 sample: the reader has no template for the transaction set, returns this, and stops.
        var error = new ReaderErrorContext(
            new Exception("No template for the 275."),
            ReaderErrorCode.InvalidSpecOrAssembly,
            0,
            new MessageErrorContext("275", "0001", "005010", "X215", ""));

        var file = Build(Isa("000000001"), Gs("1"), error);

        var transaction = Assert.Single(file.Transactions);
        Assert.Equal("0001", transaction.TransactionSetControlNumber);
        Assert.Equal(ParseProblem.Unreadable, transaction.Problem?.Code);
        Assert.Equal("InvalidSpecOrAssembly: No template for the 275.", transaction.Problem?.Message);
        Assert.Null(file.Interchanges[0].Groups[0].Ge);          // the reader stopped before it
        Assert.Null(file.Interchanges[0].Iea);
        Assert.Empty(file.Problems);
        Assert.False(file.ReadToEnd);
    }

    [Fact]
    public void Keeps_a_reader_error_about_the_file_as_a_problem_of_the_file()
    {
        // As for a file that isn't X12 at all: the reader returns this, with no transaction set, and nothing else.
        var error = new ReaderErrorContext(
            new Exception("Reached the end of the stream but did not find a valid X12 document."),
            ReaderErrorCode.ImproperEndOfFile,
            0,
            null);

        var file = Build(error);

        Assert.Empty(file.Interchanges);
        var problem = Assert.Single(file.Problems);
        Assert.Equal(ParseProblem.Unreadable, problem.Code);
        Assert.Equal(
            "ImproperEndOfFile: Reached the end of the stream but did not find a valid X12 document.",
            problem.Message);
        Assert.False(file.ReadToEnd);
    }

    [Fact]
    public void Returns_false_for_a_type_of_item_it_has_no_case_for()
    {
        var builder = new ParsedFileBuilder();

        Assert.False(builder.Add("not an EDI item"));

        var problem = Assert.Single(builder.Build().Problems);
        Assert.Equal(ParseProblem.UnexpectedItem, problem.Code);
        Assert.Equal("Unexpected item from the reader: String.", problem.Message);
    }

    private static ParsedFile Build(params object[] items)
    {
        var builder = new ParsedFileBuilder();
        foreach (var item in items)
            Assert.True(builder.Add(item));                      // every item here is one the builder knows
        return builder.Build();
    }

    private static ISA Isa(string isa13) => new() { InterchangeControlNumber_13 = isa13 };

    private static GS Gs(string gs06) => new() { GroupControlNumber_6 = gs06 };

    private static TS837P Ts837P(string st02) => new() { ST = new ST { TransactionSetControlNumber_02 = st02 } };

    private static GE Ge(string ge02) => new() { NumberOfIncludedSets_1 = "1", GroupControlNumber_2 = ge02 };

    private static IEA Iea(string iea02) => new() { NumberOfIncludedGroups_1 = "1", InterchangeControlNumber_2 = iea02 };
}
