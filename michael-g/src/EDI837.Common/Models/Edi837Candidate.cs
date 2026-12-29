using EDI837.Common.Enums;

namespace EDI837.Common.Models;

public record Edi837Candidate
{
    public string Name { get; init; } = null!;

    public string Source { get; init; } = null!;

    public byte[] RawData { get; init; } = [];

    public SourceSystemCode SourceSystem { get; init; }

}
