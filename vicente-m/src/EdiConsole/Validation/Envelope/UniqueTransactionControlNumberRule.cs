using EdiConsole.Domain.Tracking;

namespace EdiConsole.Validation.Envelope;

/// <summary>
/// SNIP 1: ST02 is unique within its group. <c>IsValid</c> can't see this: it checks one transaction set at a time.
/// </summary>
/// <remarks>
/// One issue per repeated number, stored on GS (the group is what the number must be unique in), with the number in
/// <c>TransactionSetControlNumber</c>. The same ST02 in two different groups is allowed.
/// </remarks>
public sealed class UniqueTransactionControlNumberRule : IValidationRule<GroupScope>
{
    public byte? SnipLevel => 1;

    public IEnumerable<ValidationIssue> Check(GroupScope scope)
    {
        var repeated = scope.Transactions
            .Select(transaction => transaction.TransactionSetControlNumber)
            .OfType<string>()                                   // a transaction set with no ST02 has nothing to repeat
            .GroupBy(st02 => st02)
            .Where(numbers => numbers.Count() > 1);

        foreach (var numbers in repeated)
            yield return new ValidationIssue
            {
                TransactionSetControlNumber = numbers.Key,
                Segment = "GS",
                Code = EnvelopeCodes.DuplicateMessageControlNumber,
                Message = $"ST02 {numbers.Key} appears {numbers.Count()} times in group {scope.Gs.GroupControlNumber_6}. " +
                          $"Interchange {scope.Interchange.Isa.InterchangeControlNumber_13}.",
            };
    }
}
