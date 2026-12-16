using EdiConsole.Domain.Tracking;
using EdiConsole.Ingestion;
using Microsoft.Extensions.Options;

namespace EdiConsole.Validation.Transactions;

/// <summary>
/// Policy: a billing provider must send its NPI (2010AA NM108 = XX and NM109), unless
/// <c>Ingestion:RequireBillingNpi</c> is false.
/// </summary>
/// <remarks>
/// <para>
/// A policy of ours, not a SNIP check. The template only pairs NM108 and NM109 (both or neither), so <c>IsValid</c>
/// accepts a billing provider with neither, even at SNIP 4. The reference guide in docs/Phase 3 Plan.md marks both
/// situational, with XX the only NM108 (p. 7).
/// </para>
/// <para>
/// It runs from SNIP 3, where <c>IsValid</c> starts checking that pair: the rule reports neither, and leaves one
/// without the other to <c>IsValid</c>. Below SNIP 3, nothing checks the NPI.
/// </para>
/// <para>
/// Each condition in <see cref="Check"/> says what it leaves to <c>IsValid</c>, and names the test in
/// BillingProviderNpiRuleTests that shows it.
/// </para>
/// </remarks>
public sealed class BillingProviderNpiRule(IOptions<IngestionOptions> options) : IValidationRule<BillingProviderScope>
{
    // A policy, from SNIP 3: there IsValid starts checking the NM108/NM109 pair, which the finding leaves to it.
    // Test: Each_missing_NPI_is_reported_once
    public byte? SnipLevel => 3;

    public IEnumerable<ValidationIssue> Check(BillingProviderScope scope)
    {
        // Guard: the policy is on (Ingestion:RequireBillingNpi).
        // - off: not an error: the guide marks the NPI situational.
        // Test: Only_a_policy_that_is_on_reports_a_missing_NPI
        if (!options.Value.RequireBillingNpi)
            yield break;

        // Guard: the billing provider's name is there (2010AA NM1), with NM108 and NM109.
        // - no 2010AA: IsValid reports the whole loop, as one row ("2000A 2010AA"), from SNIP 2.
        // Test: A_missing_billing_provider_name_loop_is_reported_once_by_IsValid
        if (scope.Loop.AllNM1?.Loop2010AA?.NM1_BillingProviderName is not { } nm1)
            yield break;

        // Finding: neither NM108 nor NM109. IsValid accepts it: the template only pairs the two, both or neither.
        // - one without the other: IsValid reports the missing one (ConditionalRequiredDataElementMissing), from
        //   SNIP 3, the rule's level.
        // - NM108 other than XX: IsValid reports it (InvalidCodeValue).
        // Test: Each_missing_NPI_is_reported_once
        if (string.IsNullOrEmpty(nm1.IdentificationCodeQualifier_08)
            && string.IsNullOrEmpty(nm1.ResponseContactIdentifier_09))
            yield return scope.Issue(nm1, 9, TransactionCodes.BillingProviderNpiMissing,
                "the billing provider's NPI is missing: NM108 (XX) and NM109 are required.");
    }
}
