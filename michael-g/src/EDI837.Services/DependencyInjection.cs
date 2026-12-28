using EDI837.Common.Services;
using EDI837.Data.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.IO.Abstractions;

namespace EDI837.Services;

public static class DependencyInjection
{
    public static IServiceCollection AddServicesDependencies(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddRepositoryDependencies(configuration)
            .AddScoped<IEdi837IngestionService, Edi837IngestionService>()
            .AddSingleton<IEdiFabricService, EdiFabricService>()
            .AddSingleton<IFileSystem, FileSystem>();

        return services;
    }
}
