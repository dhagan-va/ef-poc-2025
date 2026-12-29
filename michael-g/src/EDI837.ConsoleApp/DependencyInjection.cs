using EDI837.Common.Settings;
using EDI837.ConsoleApp.Interfaces.Settings;
using EDI837.ConsoleApp.Settings;
using EDI837.Services.AWS;
using EDI837.Services.FileSystem;
using Microsoft.Extensions.DependencyInjection;

namespace EDI837.ConsoleApp;

public static class DependencyInjection
{
    public static IServiceCollection AddConsoleAppDependencies(this IServiceCollection services)
    {
        services.AddSingleton<IApplicationSettings, ApplicationSettings>()
            .AddSingleton<IEdiFabricSettings, EdiFabricSettings>()
            .AddAwsServicesDependencies()
            .AddFileSystemServicesDependencies();

        return services;
    }
}
