namespace EDI837.Services.AWS.Interfaces.Settings;

public interface IAwsSettings
{
    string? AccessKey { get; }
    string? SecretKey { get; }
    string? BucketName { get; }
    Uri? ServiceUri { get; }
    bool IsEnabled { get; }
    int BatchLimit { get; }
}
