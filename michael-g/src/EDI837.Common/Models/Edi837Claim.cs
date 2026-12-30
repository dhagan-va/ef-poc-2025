namespace EDI837.Common.Models;

public record Edi837Claim
{
    public long ClaimId { get; init; }
    public string BillingProviderNpi { get; init; } = null!;
    public string PatientControlNumber { get; init; } = null!;
    public DateOnly StatementFromDate { get; init; }
    public string ClaimFrequencyCode { get; init; } = "1";
    public string? PayerClaimControlNum { get; init; }
    public string? SubscriberMemberId { get; init; }
    public decimal TotalClaimCharge { get; init; }

    public object? RawClaimPayload { get; init; }
}
