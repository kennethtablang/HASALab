using HasaLab.Core.Content;
using HasaLab.Data;
using HasaLab.Data.Import;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

/// <summary>
/// <c>hasa-judge db …</c>: HasaLabDb from the command line until HASA Console's setup wizard exists (§18.1).
/// The connection string comes from <c>--db</c>, then <c>HASA_DB</c>, then SQL Server Express on this PC.
/// </summary>
internal static class DatabaseCommands
{
    public static async Task<int> RunAsync(string? command, string? connection, string? content)
    {
        connection ??= HasaLabDatabase.ConnectionStringFromEnvironment();
        try
        {
            await using var db = HasaLabDatabase.CreateContext(connection);
            switch (command?.ToLowerInvariant())
            {
                case "init":
                    await MigrateAsync(db);
                    return await ImportAsync(db, content);
                case "migrate":
                    await MigrateAsync(db);
                    return 0;
                case "import":
                    return await ImportAsync(db, content);
                case "status":
                    return await StatusAsync(db);
                default:
                    Console.WriteLine("usage: hasa-judge db init      create or upgrade HasaLabDb, then import the problem bank");
                    Console.WriteLine("       hasa-judge db migrate   create or upgrade HasaLabDb only");
                    Console.WriteLine("       hasa-judge db import    import content/ (topics + problems) again after editing it");
                    Console.WriteLine("       hasa-judge db status    show migrations and row counts");
                    return 2;
            }
        }
        catch (SqlException e)
        {
            Console.Error.WriteLine($"SQL Server error: {e.Message}");
            Console.Error.WriteLine("Is SQL Server Express running? Use --db \"<connection string>\" or set HASA_DB to use another server.");
            return 1;
        }
    }

    private static async Task MigrateAsync(HasaLabDbContext db)
    {
        var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
        Console.WriteLine(pending.Count == 0 ? "Database is up to date." : $"Applying {pending.Count} migration(s): {string.Join(", ", pending)}");
        await HasaLabDatabase.MigrateAsync(db);
    }

    private static async Task<int> ImportAsync(HasaLabDbContext db, string? content)
    {
        var root = ProblemBankCommands.RequireRoot(content);
        var report = await ContentImporter.ImportAsync(db, ProblemBank.Load(root));
        Console.WriteLine(report);
        foreach (var warning in report.Warnings) Console.WriteLine($"  ⚠ {warning}");
        return report.Warnings.Count == 0 ? 0 : 1;
    }

    private static async Task<int> StatusAsync(HasaLabDbContext db)
    {
        var applied = (await db.Database.GetAppliedMigrationsAsync()).ToList();
        var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
        Console.WriteLine($"Database: {db.Database.GetDbConnection().Database} on {db.Database.GetDbConnection().DataSource}");
        Console.WriteLine($"Migrations: {applied.Count} applied, {pending.Count} pending");
        if (pending.Count > 0) return 1;
        Console.WriteLine($"Languages {await db.Languages.CountAsync()} · Difficulties {await db.Difficulties.CountAsync()} · " +
                          $"Topics {await db.Topics.CountAsync()} · Problems {await db.Problems.CountAsync()} " +
                          $"({await db.Problems.CountAsync(p => p.IsPublished)} published) · Test cases {await db.TestCases.CountAsync()} · " +
                          $"Rubrics {await db.Rubrics.CountAsync()} · Users {await db.Users.CountAsync()}");
        return 0;
    }
}
