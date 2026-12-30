using EDI837.Common.Services;
using EDI837.Services.File.Interfaces.Settings;
using EDI837.Services.File.Services;
using EDI837.Services.File.Settings;
using Microsoft.Extensions.DependencyInjection;
using System.IO.Abstractions;

namespace EDI837.Services.File;

public static class DependencyInjection
{
    public static IServiceCollection AddFileSystemServicesDependencies(this IServiceCollection services)
    {
        services.AddSingleton<IFileSystem, FileSystem>()
            .AddSingleton<IFileSettings, FileSettings>()
            .AddSingleton<IEdi837SourceSystemService, FileService>();
        return services;
    }
}
