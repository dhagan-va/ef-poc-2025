using EDI837.Common.Enums;
using EDI837.Common.Models;

namespace EDI837.Common.Services;

public interface IEdi837SourceSystemService
{
    bool IsEnabled { get; }

    SourceSystemCode SourceSystem { get; }

    string Source { get; }

    Task<Result<IEnumerable<Edi837Candidate>>> GetNextBatchAsync(CancellationToken cancellationToken);

    Task<Result> MarkAsHandledAsync(Edi837Candidate candidate, bool isFailure, CancellationToken cancellationToken);
}
