using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using EDI837.Common.Enums;
using EDI837.Common.Models;
using EDI837.Common.Services;
using EDI837.Services.AWS.Interfaces.Settings;
using Microsoft.Extensions.Logging;

namespace EDI837.Services.AWS.Services;

internal partial class AwsService(
    IAwsSettings settings,
    ILogger<AwsService> logger
): IEdi837SourceSystemService
{
    private readonly IAwsSettings _settings = settings;
    private readonly ILogger _logger = logger;
    private readonly Lazy<BasicAWSCredentials> _credentialsLazy = new(
        () => new(settings.AccessKey, settings.SecretKey),
        true
    );
    private readonly Lazy<AmazonS3Config> _amazonS3ConfigLazy = new(
        () => new() { ServiceURL = settings.ServiceUri!.ToString(), ForcePathStyle = true },
        true
    );

    public bool IsEnabled { get; } = settings.IsEnabled;

    public string Source => $"{SourceSystem}:{_settings.BucketName}";

    public SourceSystemCode SourceSystem { get; } = SourceSystemCode.AWS;

    public async Task<Result<IEnumerable<Edi837Candidate>>> GetNextBatchAsync(CancellationToken cancellationToken)
    {
        var bucketName = _settings.BucketName!;

        LogBucketCheckInfo(bucketName);

        var request = new ListObjectsV2Request
        {
            BucketName = bucketName,
        };

        using var client = CreateClient();
        var response = await client.ListObjectsV2Async(request, cancellationToken);
        var s3Objects = response.S3Objects
            ?.Take(_settings.BatchLimit)
            ?.ToList()
            ?? [];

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

        var copyRequest = new CopyObjectRequest
        {
            SourceBucket = _settings.BucketName,
            SourceKey = candidate.Name,
            DestinationBucket = isFailure
                ? "failed"
                : "processed",
            DestinationKey = candidate.Name
        };

        using var client = CreateClient();

        var copyResponse = await client.CopyObjectAsync(copyRequest, cancellationToken);

        if (copyResponse.HttpStatusCode == System.Net.HttpStatusCode.OK)
        {
            var deleteRequest = new DeleteObjectRequest
            {
                BucketName = _settings.BucketName,
                Key = candidate.Name
            };

            await client.DeleteObjectAsync(deleteRequest, cancellationToken);

            return Result.Success();
        }

        return Result.Failure([$"There was an issue moving {candidate.Name}"]);
    }

    private AmazonS3Client CreateClient()
        => new(_credentialsLazy.Value, _amazonS3ConfigLazy.Value);

    #region LoggerMessages

    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Checking '{bucket}' for new edi objects")]
    private partial void LogBucketCheckInfo(string bucket);

    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "No edi objects found in '{bucket}'")]
    private partial void LogNoObjectsFoundInfo(string bucket);

    [LoggerMessage(EventId = 3, Level = LogLevel.Error, Message = "An error occurred while reading '{bucket}': {message}")]
    private partial void LogBucketExceptionError(string bucket, string message, Exception exception);
    #endregion
}
