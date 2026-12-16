using EdiConsole.Domain.Tracking;
using EdiFabric.Core.ErrorCodes;
using Microsoft.Extensions.Options;

namespace EdiConsole.Validation.Envelope;

/// <summary>
/// SNIP 7: ISA07, the qualifier of the receiver's ID, holds a value the partner lists (<c>Partner:Envelope:ISA07</c>),
/// such as the reference guide's <c>30</c> (docs/Phase 3 Plan.md, p. 3).
/// </summary>
/// <remarks>
/// <para>
/// The partner's other envelope values are checked by <c>ISA.Validate()</c> and <c>GS.Validate()</c>, as code lists
/// (<see cref="PartnerEnvelopeCodes"/>). ISA07 can't be: EdiFabric gives it the same list as ISA05, so narrowing that
/// list would narrow ISA05 too, which the guide allows from HIPAA's whole list. The rule's row looks like those of
/// <c>Validate()</c>: the same code, <c>InvalidCodeValue</c>, and the same kind of message.
/// </para>
/// <para>
/// Each condition in <see cref="Check"/> says what it leaves to <c>Validate()</c>, and names the test in
/// EnvelopeValidatorTests that shows it.
/// </para>
/// </remarks>
public sealed class ReceiverQualifierRule(IOptions<PartnerOptions> options) : IValidationRule<InterchangeScope>
{
    public byte? SnipLevel => 7;

    public IEnumerable<ValidationIssue> Check(InterchangeScope scope)
    {
        // Guard: the partner lists ISA07.
        // - not listed: not an error: the partner doesn't narrow it.
        // Test: Only_a_partner_that_lists_ISA07_narrows_it
        if (!options.Value.Envelope.TryGetValue(PartnerEnvelopeCodes.Isa07, out var allowed))
            yield break;

        // Finding: ISA07 is on HIPAA's list but not on the partner's. Validate() can't tell: it has one list for ISA05
        // and ISA07.
        // - off HIPAA's list: ISA.Validate() reports it (InvalidCodeValue), from SNIP 2.
        // - empty: ISA.Validate() reports it (RequiredDataElementMissing), at every level.
        // Test: ISA07_off_the_partners_list_is_reported_once
        var isa07 = scope.Isa.ReceiverIDQualifier_7;
        if (HipaaEnvelopeCodes.For(PartnerEnvelopeCodes.Isa07)!.Contains(isa07) && !allowed.Contains(isa07))
            yield return new ValidationIssue
            {
                Segment = "ISA",
                ElementPosition = 7,
                Code = nameof(DataElementErrorCode.InvalidCodeValue),
                Message = "ISA07 (data element I05): " +
                          $"{EnvelopeSegmentCheck.NotAllowed(isa07, "the partner's guide", allowed)} " +
                          $"Interchange {scope.Isa.InterchangeControlNumber_13}.",
            };
    }
}
