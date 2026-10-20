using Microsoft.EntityFrameworkCore;

namespace FactoryPulse.Infrastructure.Data;

/// <summary>
/// Creates a DbContext outside ASP.NET (Collector console app) and inside it.
/// Default is SQLite for local development on any OS; set provider to
/// "SqlServer" with a real connection string for a plant deployment.
/// </summary>
public static class DbContextFactory
{
    public static DbContextOptions<FactoryPulseDbContext> CreateOptions(
        string provider, string connectionString)
    {
        var builder = new DbContextOptionsBuilder<FactoryPulseDbContext>();
        if (string.Equals(provider, "SqlServer", StringComparison.OrdinalIgnoreCase))
        {
            builder.UseSqlServer(connectionString);
        }
        else
        {
            builder.UseSqlite(connectionString);
        }

        return builder.Options;
    }

    public static FactoryPulseDbContext Create(string provider, string connectionString) =>
        new(CreateOptions(provider, connectionString));

    /// <summary>Default local SQLite file: &lt;FactoryPulse&gt;/data/factorypulse.db</summary>
    public static string DefaultSqliteConnectionString()
    {
        var directory = Path.Combine(Directory.GetCurrentDirectory(), "data");
        Directory.CreateDirectory(directory);
        return $"Data Source={Path.Combine(directory, "factorypulse.db")}";
    }
}
