using EDI837.Common.Enums;

namespace EDI837.Common.Models;

/// <summary>
/// Represents a potential EDI837 file
/// </summary>
public record Edi837Candidate
{
    /// <summary>
    /// The name of the source file
    /// </summary>
    public string Name { get; init; } = null!;

    /// <summary>
    /// The path or reference to where the file resides
    /// <para>
    /// NOTE: This is not necessarily the absolute path
    /// </para>
    /// </summary>
    public string Source { get; init; } = null!;

    /// <summary>
    /// The file's contents
    /// </summary>
    public byte[] RawData { get; init; } = [];

    /// <summary>
    /// Specifies the file's originating system
    /// </summary>
    public SourceSystemCode SourceSystem { get; init; }

}
