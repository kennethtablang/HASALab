using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace HasaLab.Data;

/// <summary>
/// Lets <c>dotnet ef</c> build the context without the WPF app (§12.7). Uses <c>HASA_DB</c> if set, else the
/// default SQL Server Express database (<see cref="HasaLabDbContext.DefaultConnectionString"/>).
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<HasaLabDbContext>
{
    public HasaLabDbContext CreateDbContext(string[] args) => HasaLabDatabase.CreateContext(HasaLabDatabase.ConnectionStringFromEnvironment());
}

public static class HasaLabDatabase
{
    public const string ConnectionStringVariable = "HASA_DB";

    public static string ConnectionStringFromEnvironment() =>
        Environment.GetEnvironmentVariable(ConnectionStringVariable) is { Length: > 0 } fromEnv
            ? fromEnv
            : HasaLabDbContext.DefaultConnectionString;

    public static DbContextOptions<HasaLabDbContext> Options(string connectionString) =>
        new DbContextOptionsBuilder<HasaLabDbContext>()
            .UseSqlServer(connectionString)
            .Options;

    public static HasaLabDbContext CreateContext(string connectionString) => new(Options(connectionString));

    /// <summary>Creates the database if needed and applies every pending migration (first run, and after updates).</summary>
    public static async Task MigrateAsync(HasaLabDbContext db, CancellationToken ct = default) =>
        await db.Database.MigrateAsync(ct);
}
