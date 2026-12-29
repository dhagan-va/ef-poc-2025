using EDI837.Common.Services;
using EDI837.Data.Repositories;
using EDI837.Services.Interfaces.Settings;
using EDI837.Services.Settings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EDI837.Services;

public static class DependencyInjection
{
    public static IServiceCollection AddServicesDependencies(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddRepositoryDependencies(configuration)
            .AddScoped<IEdi837IngestionService, Edi837IngestionService>()
            .AddSingleton<IEdiFabricSettings, EdiFabricSettings>()
            .AddSingleton<IEdiFabricService, EdiFabricService>();

        return services;
    }
}
