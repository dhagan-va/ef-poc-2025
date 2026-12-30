using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace EDI837.Data.Sql.EfCore.DbContexts;

internal class Hipaa5010DbContextFactory(IConfiguration configuration) : IDesignTimeDbContextFactory<Hipaa5010DbContext>
{
    private readonly IConfiguration _configuration = configuration;

    // EF Core requires a public parameterless constructor on the Factory class
    public Hipaa5010DbContextFactory()
        : this(BuildDesignTimeConfiguration())
    {
    }

    public Hipaa5010DbContext CreateDbContext(string[] args)
    {
        var connectionString = _configuration.GetConnectionString("HIPAA_5010");

        var optionsBuilder = new DbContextOptionsBuilder<Hipaa5010DbContext>();
        optionsBuilder.UseSqlServer(connectionString, sqlOptions =>
        {
            sqlOptions.MigrationsAssembly(typeof(Hipaa5010DbContext).Assembly.FullName);
        });

        return new Hipaa5010DbContext(optionsBuilder.Options);
    }

    private static IConfiguration BuildDesignTimeConfiguration() =>
        new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddEnvironmentVariables()
            .Build();
}
