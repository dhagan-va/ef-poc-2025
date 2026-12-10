using EdiConsole.Domain.Tracking;

namespace EdiConsole.Validation.Envelope;

/// <summary>
/// SNIP 1: a group's GE closes it. The GE is there, GE02 repeats GS06, and GE01 counts its transaction sets.
/// </summary>
public sealed class GroupTrailerRule : IValidationRule<GroupScope>
{
    public byte? SnipLevel => 1;

    public IEnumerable<ValidationIssue> Check(GroupScope scope)
    {
        var gs06 = scope.Gs.GroupControlNumber_6;
        var interchange = $"Interchange {scope.Interchange.Isa.InterchangeControlNumber_13}.";   // up: names the interchange

        if (scope.Ge is not { } ge)
        {
            if (!scope.ReaderStoppedInside)                     // otherwise it wasn't read, which isn't missing
                yield return Issue(null, EnvelopeCodes.GroupTrailerMissing, $"Group {gs06} has no GE. {interchange}");
            yield break;                                        // no GE, nothing more to compare
        }

        if (ge.GroupControlNumber_2 != gs06)
            yield return Issue(2, EnvelopeCodes.GroupControlNumberMismatch,
                $"GE02 {ge.GroupControlNumber_2} doesn't match GS06 {gs06}. {interchange}");

        // A count that isn't a number isn't ours to judge: it's a syntax error in GE01 itself.
        if (int.TryParse(ge.NumberOfIncludedSets_1, out var count) && count != scope.Transactions.Count)
            yield return Issue(1, EnvelopeCodes.TransactionCountMismatch,
                $"GE01 says {count} transaction set(s); group {gs06} has {scope.Transactions.Count}. {interchange}");
    }

    private static ValidationIssue Issue(int? element, string code, string message) => new()
    {
        Segment = "GE",
        ElementPosition = element,
        Code = code,
        Message = message,
    };
}
