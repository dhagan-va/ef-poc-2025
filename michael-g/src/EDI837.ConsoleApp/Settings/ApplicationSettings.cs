using EDI837.Common.Extensions;
using EDI837.ConsoleApp.Interfaces.Settings;
using Microsoft.Extensions.Configuration;

namespace EDI837.ConsoleApp.Settings;

internal sealed class ApplicationSettings(
    IConfiguration configuration
) : IApplicationSettings
{
    private const int _defaultIntervalSeconds = 10;

    public TimeSpan Interval { get; } = configuration.ParseValue(
        interval => TimeSpan.FromSeconds(
            int.TryParse(interval, out var i)
                ? Math.Clamp(Math.Abs(i), _defaultIntervalSeconds, 3600)
                : _defaultIntervalSeconds
        ),
        ["IntervalSeconds", "INTERVAL_SECONDS"],
        () => TimeSpan.FromSeconds(_defaultIntervalSeconds)
    );
}
