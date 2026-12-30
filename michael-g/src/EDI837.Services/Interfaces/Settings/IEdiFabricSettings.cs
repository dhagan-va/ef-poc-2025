using EdiFabric.Core.Model.Edi;

namespace EDI837.Services.Interfaces.Settings;

public interface IEdiFabricSettings
{
    string? LicenseKey { get; }

    int CacheRefreshRateInMinutes { get; }

    ValidationLevel ValidationLevel { get; }
}
