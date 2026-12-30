using EDI837.Common.Models;

namespace EDI837.Common.Repositories;

public interface IEdi837Repository
{
    Task<ParseSummary> SaveTransactionAsync(Edi837Transaction transmission, CancellationToken cancellationToken);
}
