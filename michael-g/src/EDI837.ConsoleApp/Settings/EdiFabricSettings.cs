using EDI837.Common.Extensions;
using EDI837.Common.Settings;
using Microsoft.Extensions.Configuration;

namespace EDI837.ConsoleApp.Settings;

internal sealed class EdiFabricSettings(IConfiguration configuration): IEdiFabricSettings
{
    private const int _defaultCacheRefreshMinutes = 3600;

    public string? LicenseKey { get; } = configuration.ParseValue(
        key => key,
        ["edifabric-key", "EDIFABRIC_KEY"]
    );

    public int CacheRefreshRateInMinutes { get; } = configuration.ParseValue(
        refresh => int.TryParse(refresh, out var refreshCache)
            ? Math.Clamp(Math.Abs(refreshCache), 10, _defaultCacheRefreshMinutes)
            : _defaultCacheRefreshMinutes,
        ["CACHE_REFRESH_RATE_MINUTES"],
        () => _defaultCacheRefreshMinutes
    );

}
