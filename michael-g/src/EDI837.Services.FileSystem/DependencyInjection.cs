using EDI837.Common.Services;
using EDI837.Services.FileSystem.Interfaces.Settings;
using EDI837.Services.FileSystem.Services;
using EDI837.Services.FileSystem.Settings;
using Microsoft.Extensions.DependencyInjection;

namespace EDI837.Services.FileSystem;

public static class DependencyInjection
{
    public static IServiceCollection AddFileSystemServicesDependencies(this IServiceCollection services)
    {
        services.AddSingleton<IFileSystemSettings, FileSystemSettings>()
            .AddSingleton<IEdi837SourceSystemService, FileSystemService>();
        return services;
    }
}
