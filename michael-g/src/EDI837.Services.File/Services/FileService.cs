using EDI837.Common.Enums;
using EDI837.Common.Models;
using EDI837.Common.Services;
using EDI837.Services.File.Interfaces.Settings;
using Microsoft.Extensions.Logging;
using System.IO.Abstractions;

namespace EDI837.Services.File.Services;

internal partial class FileService(
    IFileSettings settings,
    IFileSystem fileSystem,
    ILogger<FileService> logger
) : IEdi837SourceSystemService
{
    private readonly IFileSettings _settings = settings;
    private readonly IFileSystem _fileSystem = fileSystem;
    private readonly ILogger _logger = logger;

    private const string _logDirectoryMissingErrorMessage = "The source directory could not be found or was not specified.  Check that a configuration for 'FileSystem:SourceDirectory' in appsettings.json contains a valid directory path.";

    public bool IsEnabled { get; } = settings.IsEnabled;

    public string Source => $"{SourceSystem}:{_settings.SourceDirectory}";

    public SourceSystemCode SourceSystem { get; } = SourceSystemCode.File;

    public async Task<Result<IEnumerable<Edi837Candidate>>> GetNextBatchAsync(CancellationToken cancellationToken)
    {
        if (!IsEnabled)
        {
            return Result.Success<IEnumerable<Edi837Candidate>>([]);
        }

        var directory = _fileSystem.DirectoryInfo.Wrap(_settings.SourceDirectory);

        if (directory is null || !directory.Exists)
        {
            LogDirectoryNotFoundError();
            
            return Result.Failure<IEnumerable<Edi837Candidate>>([_logDirectoryMissingErrorMessage]);
        }

        LogDirectoryCheckInfo(directory.FullName);

        var files = directory.GetFiles("*.edi")
            ?.Take(_settings.BatchLimit)
            .ToList()
            ?? [];
        if (files.Count <= 0)
        {
            LogNoFilesFoundInfo(directory.FullName);
            return Result.Success<IEnumerable<Edi837Candidate>>([]);
        }

        var candidates = new List<Edi837Candidate>();
        foreach (var file in files)
        {
            try
            {
                var bytes = await _fileSystem.File.ReadAllBytesAsync(file.FullName, cancellationToken);
                candidates.Add(
                    new()
                    {
                        Name = file.Name,
                        RawData = bytes,
                        Source = file.FullName,
                        SourceSystem = SourceSystem
                    }
                );
            }
            catch (IOException ex)
            {
                LogFileExceptionError(file.FullName, ex.Message, ex);
            }
        }

        return Result.Success<IEnumerable<Edi837Candidate>>(candidates);
    }

    public async Task<Result> MarkAsHandledAsync(Edi837Candidate candidate, bool isFailure, CancellationToken cancellationToken)
    {
        if (candidate.SourceSystem != SourceSystem)
        {
            return Result.Failure([$"{candidate.Name} originated from {candidate.SourceSystem} and cannot be handled here"]);
        }

        var file = _fileSystem.FileInfo.New(candidate.Source);
        var target = file.Directory!.CreateSubdirectory(
            isFailure
                ? "failed"
                : "processed"
        );

        try
        {
            file.MoveTo(Path.Combine(target.FullName, file.Name), true);
        }
        catch (IOException ex)
        {
            // Still in use: leave it for the next sweep
            return Result.Failure<Edi837Candidate?>(ex);
        }

        return Result.Success();
    }

    #region LoggerMessages
    [LoggerMessage(EventId = 1, Level = LogLevel.Error, Message = _logDirectoryMissingErrorMessage)]
    private partial void LogDirectoryNotFoundError();

    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "Checking '{directoryPath}' for new edi files")]
    private partial void LogDirectoryCheckInfo(string directoryPath);

    [LoggerMessage(EventId = 3, Level = LogLevel.Information, Message = "No edi files found in '{directoryPath}'")]
    private partial void LogNoFilesFoundInfo(string directoryPath);

    [LoggerMessage(EventId = 4, Level = LogLevel.Error, Message = "An error occurred while reading '{path}': {message}")]
    private partial void LogFileExceptionError(string path, string message, Exception exception);
    #endregion
}
