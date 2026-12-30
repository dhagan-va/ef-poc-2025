namespace EDI837.Services.File.Interfaces.Settings;

public interface IFileSettings
{
    DirectoryInfo? SourceDirectory { get; }
    int BatchLimit { get; }
    bool IsEnabled { get; }
}
