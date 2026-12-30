using EDI837.Common.Models;

namespace EDI837.Common.Services;

public interface IEdi837IngestionService
{
    /// <summary>
    /// Parse an edi file and store its contents
    /// </summary>
    /// <param name="candidate">
    /// Represents a potential edi file
    /// </param>
    /// <returns>
    /// A collection of <see cref="ParseSummary"/> that holds the transactionn results
    /// </returns>
    Task<Result<IEnumerable<ParseSummary>>> IngestAsync(Edi837Candidate candidate, CancellationToken cancellationToken);
}
