using EDI837.Common.Enums;
using EDI837.Common.Models;

namespace EDI837.Common.Services;

public interface IEdi837SourceSystemService
{
    /// <summary>
    /// Indicates if the service can run
    /// </summary>
    bool IsEnabled { get; }

    /// <summary>
    /// The <see cref="SourceSystemCode"/> that specifies the originating system for edi files
    /// </summary>
    SourceSystemCode SourceSystem { get; }

    /// <summary>
    /// Typically a source directory or similar
    /// <para>
    /// NOTE: This value should not be relied on for navigating to a particular location
    /// </para>
    /// </summary>
    string Source { get; }

    /// <summary>
    /// Retrieve the next set of <see cref="Edi837Candidate"/> from the source system
    /// </summary>
    Task<Result<IEnumerable<Edi837Candidate>>> GetNextBatchAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Marks an <see cref="Edi837Candidate"/> as processed to prevent being picked up again
    /// </summary>
    /// <param name="isFailure">
    /// The flag indicating if processing was successful or not.  This typically will dictate
    /// how a candidate is handled in its respective source system
    /// </param>
    Task<Result> MarkAsHandledAsync(Edi837Candidate candidate, bool isFailure, CancellationToken cancellationToken);
}
