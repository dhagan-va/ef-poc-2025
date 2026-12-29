using EDI837.Common.Models;
using EDI837.Common.Services;
using EDI837.Services.Interfaces.Settings;
using EdiFabric;
using EdiFabric.Core.Model.Edi;
using EdiFabric.Framework.Readers;
using Microsoft.Extensions.Logging;

namespace EDI837.Services;

internal partial class EdiFabricService(
    IEdiFabricSettings settings,
    ILogger<EdiFabricService> logger
) : IEdiFabricService
{
    private readonly IEdiFabricSettings _settings = settings;
    private readonly ILogger _logger = logger;
    private const string _licenseNotFoundMessage = "There was no configured EdiFabric license key found";

    public Result LoadLicense()
    {
        var key = _settings.LicenseKey;

        if (string.IsNullOrWhiteSpace(key))
        {
            LogLicenseNotFoundError();
            return Result.Failure([_licenseNotFoundMessage]);
        }

        try
        {
            License.EnsureToken(key, _settings.CacheRefreshRateInMinutes);
            LogLicenseValidatedInfo();
        }
        catch (Exception exception)
        {
            LogLicenseError(exception.Message, exception);
            return Result.Failure(exception);
        }

        return Result.Success();
    }

    public async Task<IEnumerable<IEdiItem>> ReadAsync(Stream stream, string templateName, CancellationToken cancellationToken)
    {
        using var reader = new X12Reader(stream, templateName);
        var items = await reader.ReadToEndAsync(cancellationToken);
        return [.. items];
    }

    public async Task<Result> ValidateAsync<T>(T template, CancellationToken cancellationToken)
        where T: EdiMessage
    {
        try
        {
            LogTemplateValidationInfo(_settings.ValidationLevel);

            var (isValid, errorContext) = await template.IsValidAsync(
                cancellationToken,
                new() { ValidationLevel = _settings.ValidationLevel }
            );
            if (!isValid)
            {
                var errors = errorContext.Flatten();
                return Result.Failure(errors);
            }
        }
        catch (Exception exception)
        {
            return Result.Failure(exception);
        }

        return Result.Success();
    }

    #region LoggerMessages

    [LoggerMessage(EventId = 1, Level = LogLevel.Error, Message = "There was an issue while loading the EdiFabric license: {message}")]
    private partial void LogLicenseError(string message, Exception exception);

    [LoggerMessage(EventId = 2, Level = LogLevel.Error, Message = _licenseNotFoundMessage)]
    private partial void LogLicenseNotFoundError();

    [LoggerMessage(EventId = 3, Level = LogLevel.Information, Message = "Loading EdiFabric License...")]
    private partial void LogLoadingLicenseInfo();

    [LoggerMessage(EventId = 4, Level = LogLevel.Information, Message = "EdiFabric License Validated")]
    private partial void LogLicenseValidatedInfo();

    [LoggerMessage(EventId = 5, Level = LogLevel.Information, Message = "Validating file with SNIP level '{validationLevel}'")]
    private partial void LogTemplateValidationInfo(ValidationLevel validationLevel);
    #endregion
}
