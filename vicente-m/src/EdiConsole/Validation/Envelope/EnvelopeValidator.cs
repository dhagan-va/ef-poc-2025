using EdiConsole.Domain.Tracking;
using EdiConsole.Parsing;
using EdiFabric.Core.Model.Edi;
using Microsoft.Extensions.Options;

namespace EdiConsole.Validation.Envelope;

/// <summary>
/// <see cref="IEnvelopeValidator"/> as a walk: once through the file's interchanges and their groups. At each level it
/// checks the header and trailer on their own (<see cref="EnvelopeSegmentCheck"/>), then runs the rules registered for
/// that level (<see cref="IValidationRule{TScope}"/> of <see cref="InterchangeScope"/> or <see cref="GroupScope"/>,
/// from DI). Every check runs and every issue is returned, so the sender gets the whole list at once.
/// </summary>
/// <remarks>
/// <para>
/// The segment check isn't a rule: it needs the SNIP level to choose its code lists, and a rule only gets its scope.
/// </para>
/// <para>
/// The reader's problems outside any transaction set (<see cref="ParsedFile.Problems"/>) are envelope issues too. When
/// the reader found no ISA at all, they become one <see cref="EnvelopeCodes.InterchangeHeaderMissing"/> instead: with
/// no interchange, there's nothing to walk.
/// </para>
/// </remarks>
public sealed class EnvelopeValidator(
    IEnumerable<IValidationRule<InterchangeScope>> interchangeRules,
    IEnumerable<IValidationRule<GroupScope>> groupRules,
    IOptions<PartnerOptions> partner) : IEnvelopeValidator
{
    public IReadOnlyList<ValidationIssue> Validate(ParsedFile file, byte snipLevel)
    {
        if (file.Interchanges.Count == 0)                      // an empty file has no problems: the facade reports it
            return file.Problems.Count == 0 ? [] : [InterchangeHeaderMissing()];

        var issues = file.Problems
            .Select(problem => new ValidationIssue { Code = problem.Code, Message = problem.Message })
            .ToList();

        var forInterchange = Active(interchangeRules);         // the level is checked once per file, not per scope
        var forGroup = Active(groupRules);

        // The reader stops at its first error, inside whatever is still open: the last interchange, and its last group.
        for (var i = 0; i < file.Interchanges.Count; i++)
        {
            var interchange = file.Interchanges[i];
            var isa13 = interchange.Isa.InterchangeControlNumber_13;
            var stoppedInInterchange = !file.ReadToEnd && i == file.Interchanges.Count - 1;
            var interchangeScope = new InterchangeScope(
                interchange.Isa, interchange.Groups, interchange.Iea, ReaderStoppedInside: stoppedInInterchange);
            CheckSegments(interchange.Isa, interchange.Iea, $"Interchange {isa13}.");
            RunAll(forInterchange, interchangeScope);

            for (var g = 0; g < interchange.Groups.Count; g++)
            {
                var group = interchange.Groups[g];
                var stoppedInGroup = stoppedInInterchange && g == interchange.Groups.Count - 1;
                CheckSegments(group.Gs, group.Ge, $"Group {group.Gs.GroupControlNumber_6}, interchange {isa13}.");
                RunAll(forGroup, new GroupScope(
                    interchangeScope, group.Gs, group.Transactions, group.Ge, ReaderStoppedInside: stoppedInGroup));
            }
        }

        return issues;

        IValidationRule<T>[] Active<T>(IEnumerable<IValidationRule<T>> rules) => rules
            .Where(rule => rule.SnipLevel is null || rule.SnipLevel <= snipLevel)
            .ToArray();

        // A header and its trailer, each on its own (SNIP 1, HIPAA's lists from 2, the partner's from 7). A missing
        // trailer is a rule's.
        void CheckSegments(ControlSegment header, ControlSegment? trailer, string where)
        {
            issues.AddRange(EnvelopeSegmentCheck.Run(header, where, snipLevel, partner.Value.Envelope));
            if (trailer is not null)
                issues.AddRange(EnvelopeSegmentCheck.Run(trailer, where, snipLevel, partner.Value.Envelope));
        }

        void RunAll<T>(IValidationRule<T>[] rules, T scope)
        {
            foreach (var rule in rules)
                issues.AddRange(rule.Check(scope));
        }
    }

    // One issue for a file with no ISA, in place of the reader's problems: for a CSV, "it ends before it's complete"
    // would only confuse. The reader's own words are logged by the parser (event 403).
    private static ValidationIssue InterchangeHeaderMissing() => new()
    {
        Segment = "ISA",
        Code = EnvelopeCodes.InterchangeHeaderMissing,
        Message = "No ISA segment was found, so the file can't be read as X12.",
    };
}
