using EDI837.Common.Enums;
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
    IEnumerable<IEdi837SourceSystemService> sourceSystemServices,
    IServiceScopeFactory scopeFactory,
    IHostApplicationLifetime lifetime,
    ILogger<AppHostedService> logger
) : BackgroundService
{
    private readonly IEdiFabricService _ediService = ediService;
    private readonly ILogger _logger = logger;
    private readonly IApplicationSettings _settings = settings;
    private readonly IEnumerable<IEdi837SourceSystemService> _sourceSystemServices = sourceSystemServices;
    private readonly IHostApplicationLifetime _lifetime = lifetime;
    private readonly IServiceScopeFactory _scopeFactory = scopeFactory;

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
            foreach (var sourceSystemService in _sourceSystemServices.Where(s => s.IsEnabled))
            {
                try
                {
                    await DoWork(sourceSystemService, stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    LogServiceError(ex.Message, ex);
                }
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task DoWork(IEdi837SourceSystemService source, CancellationToken cancellationToken)
    {
        var getNextBatchResult = await source.GetNextBatchAsync(cancellationToken);
        if (getNextBatchResult.IsFailure)
        {
            OutputErrors(getNextBatchResult.Errors);
            return;
        }

        var candidates = getNextBatchResult.Value;

        if (!candidates.Any())
        {
            var nextRun = DateTime.UtcNow + _settings.Interval;
            LogNoCandidatesFoundInfo(source.SourceSystem, nextRun);
            return;
        }

        foreach (var candidate in candidates)
        {
            // Run ingest service within its own scope so it has its own
            // DbContext
            await using var scope = _scopeFactory.CreateAsyncScope();
            var ingestion = scope.ServiceProvider.GetRequiredService<IEdi837IngestionService>();

            var result = await ingestion.IngestAsync(candidate, cancellationToken);
            var isFailure = result.IsFailure;

            cancellationToken.ThrowIfCancellationRequested(); // don't fail a file on shutdown

            var handleResult = await source.MarkAsHandledAsync(candidate, isFailure, cancellationToken);
            if (handleResult.IsFailure)
            {
                LogMarkAsHandledIssueWarning(candidate.Name, string.Join(';', handleResult.Errors));
            }

            if (isFailure)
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

    [LoggerMessage(EventId = 5, Level = LogLevel.Information, Message = "No data was found within source system '{sourceSystem}'.  The next check will be at '{nextRun}'")]
    private partial void LogNoCandidatesFoundInfo(SourceSystemCode sourceSystem, DateTime nextRun);

    [LoggerMessage(EventId = 6, Level = LogLevel.Warning, Message = "There was an issue trying to mark '{name}' as handled: '{message}'")]
    private partial void LogMarkAsHandledIssueWarning(string name, string message);
    #endregion
}
