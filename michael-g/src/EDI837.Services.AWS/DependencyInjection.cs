using EDI837.Common.Services;
using EDI837.Services.AWS.Factories;
using EDI837.Services.AWS.Interfaces.Factories;
using EDI837.Services.AWS.Interfaces.Settings;
using EDI837.Services.AWS.Services;
using EDI837.Services.AWS.Settings;
using Microsoft.Extensions.DependencyInjection;

namespace EDI837.Services.AWS;

public static class DependencyInjection
{
    public static IServiceCollection AddAwsServicesDependencies(this IServiceCollection services)
    {
        services.AddSingleton<IAwsSettings, AwsSettings>()
            .AddSingleton<IEdi837SourceSystemService, AwsService>()
            .AddScoped<IAwsClientFactory, AwsClientFactory>();

        return services;
    }
}
