using System.ComponentModel.DataAnnotations;

namespace EDI837.Data.Sql.EfCore.Models;

public class DbEdi837Claim
{
    public long Id { get; set; }

    public long TransactionId { get; set; }

    public DbEdi837Transaction Transaction { get; set; } = null!;

    [Required, MaxLength(10)]
    public string BillingProviderNpi { get; set; } = null!;   // Loop 2010AA NM109 (NM108='XX')

    [Required, MaxLength(38)]
    public string PatientControlNumber { get; set; } = null!; // Loop 2300 CLM01

    public DateOnly StatementFromDate { get; set; }           // Earliest DTP*472

    [Required, MaxLength(1)]
    public string ClaimFrequencyCode { get; set; } = "1";     // Loop 2300 CLM05-3 (1=Orig, 7=Replace, 8=Void)

    [MaxLength(50)]
    public string? PayerClaimControlNum { get; set; }         // Loop 2300 REF*F8 (Original Payer ICN)

    [MaxLength(80)]
    public string? SubscriberMemberId { get; set; }           // Loop 2010BA NM109 (NM108='MI')

    public decimal TotalClaimCharge { get; set; }             // Loop 2300 CLM02

    // --- Full Parsed Payload ---
    [Required]
    public string ClaimJson { get; set; } = null!;            // Serialized Loop_2300_837P + parent context

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
