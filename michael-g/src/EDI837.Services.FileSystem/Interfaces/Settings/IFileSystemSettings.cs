namespace EDI837.Services.FileSystem.Interfaces.Settings;

public interface IFileSystemSettings
{
    DirectoryInfo? SourceDirectory { get; }
    int BatchLimit { get; }
    bool IsEnabled { get; }
}
