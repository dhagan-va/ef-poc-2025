using EdiConsole.Domain.Tracking;

namespace EdiConsole.Validation;

/// <summary>
/// One of our checks. Its type argument is its scope: the level of the file it checks, such as an interchange or a
/// group (later, a subscriber or a claim). A walk runs it once for each scope of that type, so a rule never loops over
/// the file itself.
/// </summary>
/// <typeparam name="TScope">The level it checks, e.g. <see cref="Envelope.GroupScope"/>.</typeparam>
public interface IValidationRule<in TScope>
{
    /// <summary>The SNIP level, 1–7, from which the rule runs. Null for a policy rule, which runs at every level.</summary>
    byte? SnipLevel { get; }

    /// <summary>Checks one scope. Returns no issues when everything is right, or when there's nothing to judge.</summary>
    IEnumerable<ValidationIssue> Check(TScope scope);
}
