namespace EdiConsole.Parsing;

/// <summary>
/// Turns a stream of EDI into its interchanges, groups and transaction sets. Reading only: validation is a separate step.
/// </summary>
public interface IEdiParser
{
    /// <summary>
    /// Reads the whole stream. The envelope's trailers (GE, IEA) come after every transaction set they close, so the
    /// envelope is only complete once the stream has been read to its end. An empty stream gives an empty file.
    /// </summary>
    Task<ParsedFile> ParseAsync(Stream stream, CancellationToken cancellationToken = default);
}
