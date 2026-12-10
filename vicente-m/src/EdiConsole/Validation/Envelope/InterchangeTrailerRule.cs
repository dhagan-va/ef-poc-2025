using EdiConsole.Domain.Tracking;

namespace EdiConsole.Validation.Envelope;

/// <summary>
/// SNIP 1: an interchange's IEA closes it. The IEA is there, IEA02 repeats ISA13, and IEA01 counts its groups.
/// </summary>
public sealed class InterchangeTrailerRule : IValidationRule<InterchangeScope>
{
    public byte? SnipLevel => 1;

    public IEnumerable<ValidationIssue> Check(InterchangeScope scope)
    {
        var isa13 = scope.Isa.InterchangeControlNumber_13;

        if (scope.Iea is not { } iea)
        {
            if (!scope.ReaderStoppedInside)                     // otherwise it wasn't read, which isn't missing
                yield return Issue(null, EnvelopeCodes.InterchangeTrailerMissing,
                    $"Interchange {isa13} has no IEA: the file may be cut off.");
            yield break;                                        // no IEA, nothing more to compare
        }

        if (iea.InterchangeControlNumber_2 != isa13)
            yield return Issue(2, EnvelopeCodes.InterchangeControlNumberMismatch,
                $"IEA02 {iea.InterchangeControlNumber_2} doesn't match ISA13 {isa13}.");

        // A count that isn't a number isn't ours to judge: it's a syntax error in IEA01 itself.
        if (int.TryParse(iea.NumberOfIncludedGroups_1, out var count) && count != scope.Groups.Count)
            yield return Issue(1, EnvelopeCodes.GroupCountMismatch,
                $"IEA01 says {count} functional group(s); interchange {isa13} has {scope.Groups.Count}.");
    }

    private static ValidationIssue Issue(int? element, string code, string message) => new()
    {
        Segment = "IEA",
        ElementPosition = element,
        Code = code,
        Message = message,
    };
}
