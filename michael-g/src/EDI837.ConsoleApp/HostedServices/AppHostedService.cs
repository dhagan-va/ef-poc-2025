using EDI837.Common.Models;
using EDI837.Common.Services;
using EDI837.ConsoleApp.Interfaces.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EDI837.ConsoleApp.Services;

internal partial class AppHostedService(
    IEdiFabricService ediService,
    IApplicationSettings settings,
    IServiceScopeFactory scopeFactory,
    IHostApplicationLifetime lifetime,
    ILogger<AppHostedService> logger
) : BackgroundService
{
    private readonly IEdiFabricService _ediService = ediService;
    private readonly ILogger _logger = logger;
    private readonly IApplicationSettings _settings = settings;
    private readonly IHostApplicationLifetime _lifetime = lifetime;
    private readonly IServiceScopeFactory _scopeFactory = scopeFactory;

    private const string _logDirectoryMissingErrorMessage = "The source directory could not be found or was not specified.  Check that a configuration for 'SourceDirectory' in appsettings.json contains a valid directory path.";

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        LogServiceStartingInfo(nameof(AppHostedService));
        return base.StartAsync(cancellationToken);
    }

    public override Task StopAsync(CancellationToken cancellationToken)
    {
        LogServiceStoppingInfo(nameof(AppHostedService));
        return base.StopAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var licenseResult = _ediService.LoadLicense();
        if (licenseResult.IsFailure)
        {
            OutputErrors(licenseResult.Errors);
            _lifetime.StopApplication();
            return;
        }

        using var timer = new PeriodicTimer(_settings.Interval);
        do
        {
            try
            {
                await DoWork(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogServiceError(ex.Message, ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task DoWork(CancellationToken cancellationToken)
    {
        var directory = _settings.SourceDirectory;
        if (directory is null || !directory.Exists)
        {
            LogDirectoryNotFoundError();
            OutputErrors([_logDirectoryMissingErrorMessage]);
            return;
        }

        LogDirectoryCheckInfo(directory.FullName);

        var ediFiles = directory.GetFiles("*.edi")
            .Take(_settings.BatchLimit)
            .ToList();
        if (ediFiles.Count <= 0)
        {
            var nextRun = DateTime.UtcNow + _settings.Interval;
            LogNoFilesFoundInfo(directory.FullName, nextRun);
            return;
        }

        var fileCount = Math.Min(ediFiles.Count, _settings.BatchLimit);
        var filesProcessd = 0;

        foreach (var  ediFile in ediFiles)
        {
            LogProcessIterationInfo(++filesProcessd, fileCount);

            // run ingest service within its own scope so it has its own
            // DbContext
            await using var scope = _scopeFactory.CreateAsyncScope();
            var ingestion = scope.ServiceProvider.GetRequiredService<IEdi837IngestionService>();

            var result = await ingestion.IngestAsync(ediFile, cancellationToken);

            // Ensure there's a directory for either failed/processed edi files
            // so they don't sit in the source directory and get processed again
            var target = directory.CreateSubdirectory(
                result.IsFailure
                    ? "failed"
                    : "processed"
            );

            ediFile.MoveTo(Path.Combine(target.FullName, ediFile.Name), true);

            if (result.IsFailure)
            {
                OutputErrors(result.Errors);
            }
            else
            {
                OutputSummaries(result.Value);
            }
        }
    }

    private static void OutputErrors(IEnumerable<string> errors)
    {
        if (errors?.Any() ?? false)
        {
            Console.WriteLine("========================================================================");
            Console.WriteLine("The following errors occurred:");
            Console.WriteLine();
            foreach (var error in errors)
            {
                Console.WriteLine($"ERROR: {error}");
                Console.WriteLine();
            }
            Console.WriteLine("========================================================================");
        }
    }

    private static void OutputSummaries(IEnumerable<ParseSummary> summaries)
    {
        if (summaries?.Any() ?? false)
        {
            Console.WriteLine("========================================================================");
            Console.WriteLine("Summary Result:");
            Console.WriteLine();
            foreach (var summary in summaries)
            {
                Console.WriteLine($"Transaction Id         : {summary.TransactionId}");
                Console.WriteLine($"Is Duplicate           : {summary.IsDuplicateTransaction}");
                Console.WriteLine($"Claims Added           : {summary.InsertedClaimsCount}");
                Console.WriteLine($"Duplicate Claims Found : {summary.DuplicateClaimsCount}");

                if (summary.DuplicatePatientControlNumbers.Count > 0)
                {
                    Console.WriteLine("=== Duplicate Patient Control Numbers ===");
                    foreach (var dupePcn in summary.DuplicatePatientControlNumbers)
                    {
                        Console.WriteLine($"{dupePcn}");
                    }
                }

                Console.WriteLine();
            }
            Console.WriteLine("========================================================================");
        }
    }

    #region LoggerMessages
    [LoggerMessage(EventId = 1, Level = LogLevel.Error, Message = "There was an issue while the service was running: '{message}'")]
    private partial void LogServiceError(string message, Exception exception);

    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "Processing batch of '{count}'")]
    private partial void LogProcessBatchInfo(int count);

    [LoggerMessage(EventId = 3, Level = LogLevel.Information, Message = "Starting '{name}' service...")]
    private partial void LogServiceStartingInfo(string name);

    [LoggerMessage(EventId = 4, Level = LogLevel.Information, Message = "Stopping '{name}' service...")]
    private partial void LogServiceStoppingInfo(string name);

    [LoggerMessage(EventId = 5, Level = LogLevel.Error, Message = _logDirectoryMissingErrorMessage)]
    private partial void LogDirectoryNotFoundError();

    [LoggerMessage(EventId = 6, Level = LogLevel.Information, Message = "Checking '{directoryPath}' for new edi files...")]
    private partial void LogDirectoryCheckInfo(string directoryPath);

    [LoggerMessage(EventId = 7, Level = LogLevel.Information, Message = "No edi files found in '{directoryPath}'; next run is at '{nextRunTime}'")]
    private partial void LogNoFilesFoundInfo(string directoryPath, DateTime nextRunTime);

    [LoggerMessage(EventId = 8, Level = LogLevel.Information, Message = "Processing file '{current}' out of '{total}'")]
    private partial void LogProcessIterationInfo(int current, int total);
    #endregion
}
