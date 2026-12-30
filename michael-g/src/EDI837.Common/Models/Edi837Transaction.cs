namespace EDI837.Common.Models;

public record Edi837Transaction
{
    public string SenderId { get; init; } = null!;
    public string ReceiverId { get; init; } = null!;
    public string IsaControlNumber { get; init; } = null!;
    public string GsControlNumber { get; init; } = null!;
    public string StControlNumber { get; init; } = null!;
    public string BhtOriginatorId { get; init; } = null!;
    public DateOnly? TransactionDate { get; init; }
    public string? FileName { get; init; }
    public string? RawX12Content { get; init; }
    public List<Edi837Claim> Claims { get; init; } = [];
    public string TransactionKey =>
        $"{SenderId?.Trim()}:{ReceiverId?.Trim()}:{IsaControlNumber?.Trim()}:{StControlNumber?.Trim()}:{BhtOriginatorId?.Trim()}";
}
