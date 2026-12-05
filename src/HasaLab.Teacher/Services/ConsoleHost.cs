using System.Net;
using System.Net.Sockets;
using HasaLab.Core.Content;
using HasaLab.Data;
using HasaLab.Data.Import;
using HasaLab.Hub;
using HasaLab.Hub.Sessions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HasaLab.Teacher.Services;

public enum DatabaseState { CannotConnect, NeedsSetup, NoTeacher, Ready }

public sealed record DatabaseCheck(DatabaseState State, string Message, string DatabaseName, string Server);

/// <summary>
/// The teacher PC's back end, in-process (§11): checks and sets up HasaLabDb, then runs HASA Hub (Kestrel + SignalR +
/// judge) in the background. Every Hub service is reached through <see cref="RunAsync{TService,T}"/>.
/// </summary>
public sealed class ConsoleHost(ConsoleSettings settings) : IAsyncDisposable
{
    private WebApplication? _hub;

    public ConsoleSettings Settings => settings;
    public bool IsHubRunning { get; private set; }

    /// <summary>The Hub's in-process events (§15.3); valid once the Hub is built.</summary>
    public LabEvents Events => Services.GetRequiredService<LabEvents>();

    public IServiceProvider Services => (_hub ?? throw new InvalidOperationException("HASA Hub isn't running.")).Services;

    /// <summary>Where student PCs reach this Hub: "CL2-TEACHER (192.168.1.20):5080", for the PIN screen.</summary>
    public string HubAddressText
    {
        get
        {
            var uri = new Uri(settings.HubUrls.Split(';')[0].Replace("0.0.0.0", "localhost").Replace("*", "localhost").Replace("+", "localhost"));
            if (!uri.IsLoopback || settings.HubUrls.Contains("0.0.0.0"))
            {
                var ip = LanAddress();
                return ip is null ? $"{Environment.MachineName}:{uri.Port}" : $"{Environment.MachineName} ({ip}):{uri.Port}";
            }
            return $"{uri.Host}:{uri.Port} (this PC only)";
        }
    }

    /// <summary>§18.3: where student PCs download pushed updates (HASA Student uses the address it connected to).</summary>
    public string UpdateFeedText
    {
        get
        {
            var uri = new Uri(settings.HubUrls.Split(';')[0].Replace("0.0.0.0", "localhost").Replace("*", "localhost").Replace("+", "localhost"));
            var host = !uri.IsLoopback || settings.HubUrls.Contains("0.0.0.0") ? LanAddress() ?? Environment.MachineName : uri.Host;
            return $"{uri.Scheme}://{host}:{uri.Port}/{Protocol.LabUpdateRoutes.Feed}";
        }
    }

    // ── Database (§18.1 first-run setup) ─────────────────────────────────────────────

    public async Task<DatabaseCheck> CheckDatabaseAsync(CancellationToken ct = default)
    {
        var builder = new SqlConnectionStringBuilder(settings.EffectiveConnectionString);
        var name = builder.InitialCatalog is { Length: > 0 } n ? n : "HasaLabDb";
        var server = builder.DataSource;
        try
        {
            // Server first (master), so "SQL Server isn't running" and "the database isn't created yet" read differently.
            var master = new SqlConnectionStringBuilder(builder.ConnectionString) { InitialCatalog = "master", ConnectTimeout = 8 };
            await using (var connection = new SqlConnection(master.ConnectionString))
            {
                await connection.OpenAsync(ct);
                await using var command = new SqlCommand("SELECT DB_ID(@name)", connection);
                command.Parameters.AddWithValue("@name", name);
                if (await command.ExecuteScalarAsync(ct) is null or DBNull)
                    return new(DatabaseState.NeedsSetup, $"The database {name} doesn't exist yet on {server}.", name, server);
            }

            await using var db = HasaLabDatabase.CreateContext(settings.EffectiveConnectionString);
            var pending = (await db.Database.GetPendingMigrationsAsync(ct)).Count();
            if (pending > 0)
                return new(DatabaseState.NeedsSetup, $"The database {name} needs {pending} update(s) for this version of HASA Lab.", name, server);
            if (!await db.Problems.AnyAsync(ct))
                return new(DatabaseState.NeedsSetup, $"The database {name} has no problem bank yet.", name, server);
            if (!await db.Teachers.AnyAsync(ct))
                return new(DatabaseState.NoTeacher, "Create the first teacher account.", name, server);
            return new(DatabaseState.Ready, $"{name} on {server}", name, server);
        }
        catch (Exception e) when (e is SqlException or InvalidOperationException or ArgumentException)
        {
            return new(DatabaseState.CannotConnect, $"Can't reach SQL Server at {server}: {e.Message}", name, server);
        }
    }

    /// <summary>Creates or upgrades the database, then imports the problem bank from <c>content\</c>.</summary>
    public async Task<ImportReport> SetUpDatabaseAsync(CancellationToken ct = default)
    {
        var root = ProblemBank.FindRoot()
                   ?? throw new InvalidOperationException("The problem bank (content folder) wasn't found next to HASA Console.");
        await using var db = HasaLabDatabase.CreateContext(settings.EffectiveConnectionString);
        await HasaLabDatabase.MigrateAsync(db, ct);
        return await ContentImporter.ImportAsync(db, ProblemBank.Load(root), ct);
    }

    // ── HASA Hub ──────────────────────────────────────────────────────────────────────

    /// <summary>Builds the Hub (services usable at once, e.g. for sign-in) without listening yet.</summary>
    public void BuildHub()
    {
        if (_hub is not null) return;
        _hub = HasaHubHost.Build(new HubOptions
        {
            ConnectionString = settings.EffectiveConnectionString,
            LabName = settings.EffectiveLabName,
            Urls = settings.HubUrls,
            EnableDiscovery = settings.EnableDiscovery,
            AdvertisedPort = new Uri(settings.HubUrls.Split(';')[0].Replace("0.0.0.0", "localhost").Replace("*", "localhost").Replace("+", "localhost")).Port,
        });
    }

    /// <summary>Starts listening for student PCs (TCP 5080, UDP 5081 discovery).</summary>
    public async Task StartHubAsync()
    {
        BuildHub();
        if (IsHubRunning) return;
        await _hub!.StartAsync();
        IsHubRunning = true;
    }

    public async Task<T> RunAsync<TService, T>(Func<TService, Task<T>> action) where TService : notnull
    {
        BuildHub();
        await using var scope = _hub!.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<TService>());
    }

    public Task RunAsync<TService>(Func<TService, Task> action) where TService : notnull =>
        RunAsync<TService, int>(async s => { await action(s); return 0; });

    public async ValueTask DisposeAsync()
    {
        if (_hub is null) return;
        try
        {
            if (IsHubRunning) await _hub.StopAsync(new CancellationTokenSource(TimeSpan.FromSeconds(5)).Token);
        }
        finally
        {
            await _hub.DisposeAsync();
            _hub = null;
            IsHubRunning = false;
        }
    }

    private static string? LanAddress()
    {
        try
        {
            return Dns.GetHostAddresses(Dns.GetHostName())
                .FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a))?.ToString();
        }
        catch (SocketException)
        {
            return null;
        }
    }
}
