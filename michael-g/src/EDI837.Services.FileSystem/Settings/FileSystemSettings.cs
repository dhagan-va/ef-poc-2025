using EDI837.Common.Extensions;
using Microsoft.Extensions.Configuration;
using EDI837.Services.FileSystem.Interfaces.Settings;

namespace EDI837.Services.FileSystem.Settings;

internal class FileSystemSettings(
    IConfiguration configuration
)
: IFileSystemSettings
{
    public DirectoryInfo? SourceDirectory { get; } = configuration.ParseValue(
        dir => new DirectoryInfo(dir),
        ["source-directory", "FileSystem:SourceDirectory", "SOURCE_DIRECTORY"]
    );

    public int BatchLimit { get; } = configuration.ParseValue(
        batchLimit => int.TryParse(batchLimit, out var limit)
            ? Math.Clamp(limit, 1, 10)
            : 10,
        ["FileSystem:BatchLimit"],
        () => 10
    );

    public bool IsEnabled { get; } = configuration.ParseValue(
        isEnabled => bool.TryParse(isEnabled, out var enabled) && enabled,
        ["FileSystem:IsEnabled"]
    );
}
