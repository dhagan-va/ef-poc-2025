using EDI837.Common.Repositories;
using EDI837.Data.Sql.EfCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EDI837.Data.Repositories;

public static class DependencyInjection
{
    public static IServiceCollection AddRepositoryDependencies(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddEfCoreDependencies(configuration)
            .AddScoped<IEdi837Repository, Edi837Repository>();

        return services;
    }
}
