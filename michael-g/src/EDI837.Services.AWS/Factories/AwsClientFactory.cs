using Amazon.Runtime;
using Amazon.S3;
using EDI837.Services.AWS.Interfaces.Factories;
using EDI837.Services.AWS.Interfaces.Settings;
using Microsoft.Extensions.Logging;

namespace EDI837.Services.AWS.Factories;

internal partial class AwsClientFactory(
    IAwsSettings settings,
    ILogger<AwsClientFactory> logger
): IAwsClientFactory
{
    private readonly IAwsSettings _settings = settings;
    private readonly ILogger _logger = logger;

    public IAmazonS3? CreateClient()
    {
        var accessKey = _settings.AccessKey;
        var secretKey = _settings.SecretKey;
        var uri = _settings.ServiceUri;

        if (string.IsNullOrWhiteSpace(accessKey)
            || string.IsNullOrWhiteSpace(secretKey)
            || uri is null
        )
        {
            LogMissingCredentialsInfo();
            return null;
        }
        var credentials = new BasicAWSCredentials(accessKey, secretKey);
        var config = new AmazonS3Config()
        {
            ServiceURL = uri.ToString(),
            ForcePathStyle = true
        };

        return new AmazonS3Client(credentials, config);
    }

    #region LoggerMessages
    [LoggerMessage(EventId = 1, Level = LogLevel.Error, Message = "Could not create an AWS client; missing one or more of the following configurations - AWS:AccessKey, AWS:SecretKey, AWS:ServiceUri")]
    private partial void LogMissingCredentialsInfo();

    #endregion
}
