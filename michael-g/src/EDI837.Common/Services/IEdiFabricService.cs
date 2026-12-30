using EDI837.Common.Models;
using EdiFabric.Core.Model.Edi;

namespace EDI837.Common.Services;

public interface IEdiFabricService
{
    Result LoadLicense();

    Task<IEnumerable<IEdiItem>> ReadAsync(Stream stream, string templateName, CancellationToken cancellation);

    Task<Result> ValidateAsync<T>(T template, CancellationToken cancellationToken)
        where T : EdiMessage;
}
