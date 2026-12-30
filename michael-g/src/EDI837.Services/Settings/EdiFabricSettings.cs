using EDI837.Common.Extensions;
using EDI837.Services.Interfaces.Settings;
using EdiFabric.Core.Model.Edi;
using Microsoft.Extensions.Configuration;

namespace EDI837.Services.Settings;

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

    public ValidationLevel ValidationLevel { get; } = configuration.ParseValue(
        valLevel => valLevel switch
        {
            "1" or "SyntaxOnly_SNIP1" => ValidationLevel.SyntaxOnly_SNIP1,
            "3" or "Balancing_SNIP3" => ValidationLevel.Balancing_SNIP3,
            "4" or "InterSegment_SNIP4" => ValidationLevel.InterSegment_SNIP4,
            _ => ValidationLevel.LimitsAndCodes_SNIP2
        },
        ["ValidationLevel", "VALIDATION_LEVEL"],
        () => ValidationLevel.LimitsAndCodes_SNIP2
    );
}
