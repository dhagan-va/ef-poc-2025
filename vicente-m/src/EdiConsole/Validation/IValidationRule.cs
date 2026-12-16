using EdiConsole.Domain.Tracking;

namespace EdiConsole.Validation;

/// <summary>
/// One of our checks. Its type argument is its scope: the level of the file it checks, such as a group
/// (<see cref="Envelope.GroupScope"/>) or a claim (<see cref="Transactions.ClaimScope"/>). A walk runs it once for each
/// scope of that type, so a rule never loops over the file itself.
/// </summary>
/// <typeparam name="TScope">The level it checks, e.g. <see cref="Transactions.SubscriberScope"/>.</typeparam>
public interface IValidationRule<in TScope>
{
    /// <summary>
    /// The SNIP level, 1–7, from which the rule runs: a SNIP check's own level. A policy rule, which is no SNIP check,
    /// gives the level from which <c>IsValid</c> checks what the rule leaves to it, or null if it leaves nothing: then
    /// it runs at every level.
    /// </summary>
    byte? SnipLevel { get; }

    /// <summary>
    /// Whether the gate skips this rule when <c>IsValid</c> found a structural error in the transaction, such as a
    /// segment out of place: the tree may then hold data under the wrong claim, and a rule comparing values would read
    /// it. True by default. A rule that checks one value against a list returns false: a code is right or wrong
    /// whatever else is broken. Envelope rules run before <c>IsValid</c>, so the gate doesn't apply to them.
    /// </summary>
    bool SkipOnStructuralError => true;

    /// <summary>Checks one scope. Returns no issues when everything is right, or when there's nothing to judge.</summary>
    /// <remarks>
    /// Comment each condition in an implementation the same way:
    /// <list type="bullet">
    /// <item><c>Guard:</c> and what must hold for the rule to go on, or <c>Finding:</c> and what it reports, with why
    /// <c>IsValid</c> accepts that;</item>
    /// <item>a line for each case the condition doesn't report, saying who does (<c>IsValid</c>, with its code) or that
    /// it isn't an error;</item>
    /// <item><c>Test:</c> the test that backs it, with a row for each case. It runs the validator as the app registers
    /// it, so it shows who reports each case, and that it's reported once.</item>
    /// </list>
    /// For example:
    /// <code>
    /// // Guard: the subscriber is the patient (SBR02 = 18).
    /// // - SBR02 empty: not an error: the patient is a dependent (2000C).
    /// // - no SBR: IsValid reports it (RequiredSegmentMissing).
    /// // Test: Only_a_subscriber_who_is_the_patient_is_judged_by_the_patient_rules
    /// </code>
    /// </remarks>
    IEnumerable<ValidationIssue> Check(TScope scope);
}
