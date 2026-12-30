using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using EDI837.Common.Enums;
using EDI837.Common.Models;
using EDI837.Common.Services;
using EDI837.Services.AWS.Interfaces.Factories;
using EDI837.Services.AWS.Interfaces.Settings;
using Microsoft.Extensions.Logging;

namespace EDI837.Services.AWS.Services;

internal partial class AwsService(
    IAwsClientFactory clientFactory,
    IAwsSettings settings,
    ILogger<AwsService> logger
): IEdi837SourceSystemService
{
    private readonly IAwsClientFactory _clientFactory = clientFactory;
    private readonly IAwsSettings _settings = settings;
    private readonly ILogger _logger = logger;

    private const string _logAwsClientNotCreatedMessage = "An AWS client could not be created.  Check that a configuration exists for AWS:AccessKey and AWS:SecretKey in the application's appsettings.json file";

    public bool IsEnabled { get; } = settings.IsEnabled;

    public string Source => $"{SourceSystem}:{_settings.BucketName}";

    public SourceSystemCode SourceSystem { get; } = SourceSystemCode.AWS;

    public async Task<Result<IEnumerable<Edi837Candidate>>> GetNextBatchAsync(CancellationToken cancellationToken)
    {
        if (!IsEnabled)
        {
            return Result.Success<IEnumerable<Edi837Candidate>>([]);
        }

        var bucketName = _settings.BucketName!;

        LogBucketCheckInfo(bucketName);

        var request = new ListObjectsV2Request
        {
            BucketName = bucketName
        };

        using var client = _clientFactory.CreateClient();
        if (client is null)
        {
            return Result.Failure<IEnumerable<Edi837Candidate>>([_logAwsClientNotCreatedMessage]);
        }

        var response = await client.ListObjectsV2Async(request, cancellationToken);
        var s3Objects = (response.S3Objects ?? [])
            .Where(s3 => s3.Key.EndsWith(".edi", StringComparison.OrdinalIgnoreCase))
            .Take(_settings.BatchLimit)
            .ToList();

        if (s3Objects.Count <= 0)
        {
            LogNoObjectsFoundInfo(bucketName);
            return Result.Success<IEnumerable<Edi837Candidate>>([]);
        }

        var candidates = new List<Edi837Candidate>();
        foreach (var s3Object in s3Objects)
        {
            try
            {
                using var getObjResponse = await client.GetObjectAsync(bucketName, s3Object.Key, cancellationToken);
                using var ms = new MemoryStream();
                await getObjResponse.ResponseStream.CopyToAsync(ms, cancellationToken);

                var name = getObjResponse.Key;
                candidates.Add(
                    new()
                    {
                        Name = name,
                        RawData = ms.ToArray(),
                        Source = $"{bucketName}/{name}",
                        SourceSystem = SourceSystem
                    }
                );
            }
            catch (Exception ex)
            {
                LogBucketExceptionError(bucketName, ex.Message, ex);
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

        var bucketName = _settings.BucketName;
        var targetBucket = isFailure
            ? "failed"
            : "processed";

        var copyRequest = new CopyObjectRequest
        {
            SourceBucket = bucketName,
            SourceKey = candidate.Name,
            DestinationBucket = targetBucket,
            DestinationKey = candidate.Name
        };

        using var client = _clientFactory.CreateClient();
        if (client is null)
        {
            return Result.Failure<IEnumerable<Edi837Candidate>>([_logAwsClientNotCreatedMessage]);
        }

        try
        {
            var copyResponse = await client.CopyObjectAsync(copyRequest, cancellationToken);

            if (copyResponse.HttpStatusCode == System.Net.HttpStatusCode.OK)
            {
                var deleteRequest = new DeleteObjectRequest
                {
                    BucketName = bucketName,
                    Key = candidate.Name
                };

                await client.DeleteObjectAsync(deleteRequest, cancellationToken);

                return Result.Success();
            }

            throw new Exception($"There was an issue moving '{candidate.Name}' from '{bucketName}' to '{targetBucket}'");
        }
        catch (Exception exception)
        {
            LogMovingExceptionError(exception.Message, exception);
            return Result.Failure(exception);
        }
    }

    #region LoggerMessages

    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Checking '{bucket}' for new edi objects")]
    private partial void LogBucketCheckInfo(string bucket);

    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "No edi objects found in '{bucket}'")]
    private partial void LogNoObjectsFoundInfo(string bucket);

    [LoggerMessage(EventId = 3, Level = LogLevel.Error, Message = "An error occurred while reading '{bucket}': {message}")]
    private partial void LogBucketExceptionError(string bucket, string message, Exception exception);

    [LoggerMessage(EventId = 4, Level = LogLevel.Error, Message = "{message}")]
    private partial void LogMovingExceptionError(string message, Exception exception);
    #endregion
}
