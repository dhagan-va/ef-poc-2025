namespace EDI837.ConsoleApp.Interfaces.Settings;

internal interface IApplicationSettings
{
    DirectoryInfo? SourceDirectory { get; }

    TimeSpan Interval { get; }

    int BatchLimit { get; }
}
