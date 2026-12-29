namespace EDI837.Common.Enums;

/// <summary>
/// Specifies where an edi file originated from
/// </summary>
public enum SourceSystemCode
{
    /// <summary>
    /// The source is unspecified or unknown
    /// </summary>
    Unknown = 0,

    /// <summary>
    /// The source is from a file directory
    /// </summary>
    FileSystem = 1,

    /// <summary>
    /// The source is from an AWS call
    /// </summary>
    AWS = 2
}
