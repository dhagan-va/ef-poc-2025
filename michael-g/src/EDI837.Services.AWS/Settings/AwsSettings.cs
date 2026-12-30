using EDI837.Common.Extensions;
using EDI837.Services.AWS.Interfaces.Settings;
using Microsoft.Extensions.Configuration;

namespace EDI837.Services.AWS.Settings;

internal class AwsSettings(IConfiguration configuration) : IAwsSettings
{
    public string? AccessKey { get; } = configuration.ParseValue(
        key => key,
        ["AWS:AccessKey", "AWS_ACCESS_KEY"]
    );

    public string? SecretKey { get; } = configuration.ParseValue(
        key => key,
        ["AWS:SecretKey", "AWS_SECRET_KEY"]
    );

    public string? BucketName { get; } = configuration.ParseValue(
        key => key,
        ["aws-bucket-name", "AWS:BucketName"]
    );

    public Uri? ServiceUri { get; } = configuration.ParseValue(
        uri => new Uri(uri),
        ["AWS:ServiceUri"],
        () => new Uri("http://127.0.0.1:5000")
    );
    public int BatchLimit { get; } = configuration.ParseValue(
        batchLimit => int.TryParse(batchLimit, out var limit)
            ? Math.Clamp(limit, 1, 10)
            : 1,
        ["AWS:BatchLimit"],
        () => 1
    );

    public bool IsEnabled { get; } = configuration.ParseValue(
        isEnabled => bool.TryParse(isEnabled, out var enabled) && enabled,
        ["AWS:IsEnabled"]
    );
}
