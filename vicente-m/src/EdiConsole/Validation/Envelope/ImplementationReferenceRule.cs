using EdiConsole.Domain.Tracking;

namespace EdiConsole.Validation.Envelope;

/// <summary>
/// SNIP 2: each transaction set names its group's implementation guide. ST03 = GS08, e.g. both <c>005010X222A1</c>.
/// </summary>
/// <remarks>
/// <para>
/// An empty ST03 isn't a mismatch: X12 says the group's GS08 applies then. HIPAA's 837P requires ST03, but saying so is
/// <c>IsValid</c>'s job, on the transaction set.
/// </para>
/// <para>
/// Only the 837Ps are compared. For any other transaction set, the parser keeps no ST: it's rejected for its own
/// reason (<c>UnsupportedTransaction</c>, <c>Unreadable</c>), and from SNIP 2 its group's GS08 is off HIPAA's list.
/// </para>
/// </remarks>
public sealed class ImplementationReferenceRule : IValidationRule<GroupScope>
{
    public byte? SnipLevel => 2;

    public IEnumerable<ValidationIssue> Check(GroupScope scope)
    {
        var gs08 = scope.Gs.VersionAndRelease_8;

        foreach (var parsed in scope.Transactions)
        {
            var st03 = parsed.Transaction?.ST?.ImplementationConventionPreference_03;
            if (string.IsNullOrEmpty(st03) || st03 == gs08)
                continue;

            yield return new ValidationIssue
            {
                TransactionSetControlNumber = parsed.TransactionSetControlNumber,
                Segment = "GS",
                ElementPosition = 8,
                Code = EnvelopeCodes.ImplementationReferenceMismatch,
                Message = $"ST03 {st03} of transaction set {parsed.TransactionSetControlNumber} doesn't match " +
                          $"GS08 {gs08} of group {scope.Gs.GroupControlNumber_6}. " +
                          $"Interchange {scope.Interchange.Isa.InterchangeControlNumber_13}.",
            };
        }
    }
}
