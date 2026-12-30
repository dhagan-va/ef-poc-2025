using System.ComponentModel.DataAnnotations;

namespace EDI837.Data.Sql.EfCore.Models;

public class DbEdi837Transaction
{
    public long Id { get; set; }

    [Required, MaxLength(15)]
    public string SenderId { get; set; } = null!;          // ISA06 (Trimmed)

    [Required, MaxLength(15)]
    public string ReceiverId { get; set; } = null!;        // ISA08 (Trimmed)

    [Required, MaxLength(9)]
    public string IsaControlNumber { get; set; } = null!;  // ISA13

    [Required, MaxLength(9)]
    public string GsControlNumber { get; set; } = null!;   // GS06

    [Required, MaxLength(9)]
    public string StControlNumber { get; set; } = null!;   // ST02

    [Required, MaxLength(50)]
    public string BhtOriginatorId { get; set; } = null!;   // BHT03

    public DateOnly? TransactionDate { get; set; }         // BHT04

    [MaxLength(255)]
    public string? FileName { get; set; }

    public string? RawX12Content { get; set; }             // Optional: original raw EDI text

    public DateTime ProcessedAtUtc { get; set; } = DateTime.UtcNow;

    // Navigation property
    public ICollection<DbEdi837Claim> Claims { get; set; } = [];
}
