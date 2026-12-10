using EdiConsole.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace EdiConsole.Tests.Support;

/// <summary>
/// A throwaway database on the local SQL Server Express, built from the app's migrations and dropped on dispose. The
/// name is random, so the app's own databases are never touched.
/// </summary>
internal sealed class TestDatabase : IAsyncDisposable
{
    /// <summary>The server the app uses in development (appsettings.Development.json), with Windows authentication.</summary>
    public const string Server = @".\SQLEXPRESS";

    private TestDatabase(string connectionString) => ConnectionString = connectionString;

    public string ConnectionString { get; }

    /// <summary>Creates the database and applies every migration. Fails with a clear message if SQL Server can't.</summary>
    public static async Task<TestDatabase> CreateAsync()
    {
        var connectionString = new SqlConnectionStringBuilder
        {
            DataSource = Server,
            InitialCatalog = "EdiIngestion_Test_" + Guid.NewGuid().ToString("N")[..12],
            IntegratedSecurity = true,
            TrustServerCertificate = true,
        }.ConnectionString;

        var database = new TestDatabase(connectionString);
        try
        {
            await using var context = database.CreateContext();
            await context.Database.MigrateAsync();   // creates the database, then applies the migrations, as "database update" does
        }
        catch (SqlException ex)
        {
            throw new InvalidOperationException(
                $"Couldn't create a test database on {Server}. These tests need SQL Server Express running locally, with " +
                $"Windows authentication, as the app does. SQL Server said: {ex.Message}", ex);
        }

        return database;
    }

    /// <summary>A context on this database, to read what a run saved.</summary>
    public EdiDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<EdiDbContext>().UseSqlServer(ConnectionString).Options);

    public async ValueTask DisposeAsync()
    {
        await using var context = CreateContext();
        await context.Database.EnsureDeletedAsync();
    }
}
