using Amazon.S3;

namespace EDI837.Services.AWS.Interfaces.Factories;

internal interface IAwsClientFactory
{
    IAmazonS3? CreateClient();
}
