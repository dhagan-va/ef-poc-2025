using EDI837.Data.Sql.EfCore.DbContexts;
using EDI837.Data.Sql.EfCore.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EDI837.Data.Sql.EfCore;

public static class DependencyInjection
{
    public static IServiceCollection AddEfCoreDependencies(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("HIPAA_5010");
        services.AddDbContext<Hipaa5010DbContext>(
            options => options.UseSqlServer(
                connectionString,
                sqlOptions => sqlOptions.MigrationsAssembly(typeof(Hipaa5010DbContext).Assembly.FullName)
            )
        );

        services.AddScoped<IHipaa5010DbContext>(sp => sp.GetRequiredService<Hipaa5010DbContext>());

        return services;
    }
}
