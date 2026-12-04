using HasaLab.Core.Entities;
using HasaLab.Data;
using HasaLab.Hub;
using HasaLab.Hub.Accounts;
using HasaLab.Hub.Judging;
using HasaLab.Hub.Sessions;
using HasaLab.Protocol;
using Microsoft.AspNetCore.Builder;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

/// <summary>
/// <c>hasa-judge hub …</c>: runs HASA Hub without HASA Console, for trying sign-in and sessions from student PCs.
/// Setup commands (first teacher, sections, class lists) run and exit. While the Hub runs, its console accepts a few
/// teacher commands (start a session, lock, broadcast, end, approve registrations); HASA Console replaces all of this.
/// </summary>
internal static class HubCommands
{
    public const string Usage = """
        usage: hasa-judge hub [--db <cs>] [--lab <name>] [--port <port>] [--local] [--teacher <username>]
               hasa-judge hub teacher <username> <password> [--name <full name>]
               hasa-judge hub section <teacher username> <code> <course> <school year> <term>
               hasa-judge hub classlist <teacher username> <section code> <file.csv>
        """;

    public static async Task<int> RunAsync(string[] positional, string? connection, string? lab, string? port, string? name,
        string? teacher, bool localOnly)
    {
        var options = new HubOptions
        {
            ConnectionString = connection ?? HasaLabDatabase.ConnectionStringFromEnvironment(),
            LabName = lab ?? Environment.MachineName,
        };
        if (int.TryParse(port, out var p))
        {
            options.Urls = $"http://0.0.0.0:{p}";
            options.AdvertisedPort = p;
        }
        if (localOnly)
        {
            // This PC only: no LAN listener and no discovery (and so no Windows Firewall prompt).
            options.Urls = options.Urls.Replace("0.0.0.0", "127.0.0.1");
            options.EnableDiscovery = false;
        }

        try
        {
            await using (var db = HasaLabDatabase.CreateContext(options.ConnectionString))
            {
                if ((await db.Database.GetPendingMigrationsAsync()).Any())
                {
                    Console.Error.WriteLine("HasaLabDb is missing or out of date. Run: hasa-judge db init");
                    return 1;
                }
            }

            await using var app = HasaHubHost.Build(options);
            switch (positional.FirstOrDefault()?.ToLowerInvariant())
            {
                case null:
                    return await ServeAsync(app, options, teacher);
                case "teacher" when positional.Length >= 3:
                    return await RunScopedAsync(app, async scope =>
                    {
                        var created = await scope.GetRequiredService<AccountService>().CreateFirstTeacherAsync(positional[1], name ?? positional[1], positional[2]);
                        Console.WriteLine($"Created teacher \"{positional[1]}\" (id {created.TeacherId}).");
                    });
                case "section" when positional.Length >= 6 && byte.TryParse(positional[5], out var term):
                    return await RunScopedAsync(app, async scope =>
                    {
                        var teacherId = await TeacherIdAsync(scope, positional[1]);
                        var section = await scope.GetRequiredService<AccountService>().CreateSectionAsync(teacherId, positional[2], positional[3], positional[4], term);
                        Console.WriteLine($"Section {section.Code}: enrollment code {section.EnrollmentCode} (open)");
                    });
                case "classlist" when positional.Length >= 4:
                    return await RunScopedAsync(app, async scope =>
                    {
                        var teacherId = await TeacherIdAsync(scope, positional[1]);
                        var sectionId = await SectionIdAsync(scope, teacherId, positional[2]);
                        var parsed = ClassListCsv.Parse(await File.ReadAllTextAsync(positional[3]));
                        foreach (var problem in parsed.Problems) Console.WriteLine($"  skipped: {problem}");
                        var result = await scope.GetRequiredService<AccountService>().ImportClassListAsync(teacherId, sectionId, parsed.Rows);
                        Console.WriteLine($"Class list: {result.Added} added, {result.Updated} updated, {result.ActivatedRegistrations} waiting registration(s) activated.");
                    });
                default:
                    Console.WriteLine(Usage);
                    return 2;
            }
        }
        catch (SqlException e)
        {
            Console.Error.WriteLine($"SQL Server error: {e.Message}");
            return 1;
        }
    }

    // ── Serving, with a small teacher console ────────────────────────────────────────

    private static async Task<int> ServeAsync(WebApplication app, HubOptions options, string? teacherName)
    {
        await app.StartAsync();
        Console.WriteLine($"HASA Hub \"{options.LabName}\" is listening on {options.Urls}" +
                          (options.EnableDiscovery ? $" (discovery on UDP {options.DiscoveryPort})." : " (this PC only)."));
        if (options.EnableDiscovery)
            Console.WriteLine("Allow it through Windows Firewall on private networks if student PCs can't connect.");

        int? teacherId = null;
        try
        {
            await using var scope = app.Services.CreateAsyncScope();
            teacherId = await TeacherIdAsync(scope.ServiceProvider, teacherName);
        }
        catch (AccountException e)
        {
            Console.WriteLine($"Teacher commands are off: {e.Message}");
        }
        if (teacherId is { } id) Console.WriteLine("Type 'help' for teacher commands, 'quit' to stop.");

        // Live results, until HASA Console's tiles exist (Phase 6).
        app.Services.GetRequiredService<LabEvents>().SubmissionJudged += j =>
            Console.WriteLine($"  [{DateTime.Now:HH:mm:ss}] {j.StudentName} · {j.ProblemTitle}: {j.Verdict} {j.Score:0.##}/{j.Points:0.##}");

        var lifetime = app.Services.GetRequiredService<IHostApplicationLifetime>();
        var console = new TeacherConsole(app.Services, teacherId);
        while (!lifetime.ApplicationStopping.IsCancellationRequested)
        {
            var line = await ReadLineAsync(lifetime.ApplicationStopping);
            if (line is null)
            {
                // No console input (e.g. started by a script): just keep serving.
                await app.WaitForShutdownAsync();
                break;
            }
            if (line.Trim() is "quit" or "exit") break;
            if (teacherId is null) continue;
            try
            {
                await console.RunAsync(line.Trim());
            }
            catch (AccountException e)
            {
                Console.WriteLine($"  {e.Message}");
            }
        }
        await app.StopAsync();
        return 0;
    }

    private static async Task<string?> ReadLineAsync(CancellationToken ct)
    {
        try
        {
            return await Console.In.ReadLineAsync(ct);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }

    private sealed class TeacherConsole(IServiceProvider services, int? teacherId)
    {
        private int? _sessionId;

        public async Task RunAsync(string line)
        {
            var (command, rest) = line.IndexOf(' ') is var i and > 0 ? (line[..i].ToLowerInvariant(), line[(i + 1)..].Trim()) : (line.ToLowerInvariant(), "");
            await using var scope = services.CreateAsyncScope();
            var sp = scope.ServiceProvider;
            var sessions = sp.GetRequiredService<SessionService>();
            var me = teacherId!.Value;
            switch (command)
            {
                case "":
                    return;
                case "help":
                    Console.WriteLine("""
                          start <section code> <problem> [<problem> …] [--minutes 60]   start a session; problems by folder name or number (e.g. 213)
                          lock [message] | unlock                                     lock or unlock the screens in the session
                          say <message> | warn <message> | urgent <message>           broadcast a message
                          end [summary]                                               end the session
                          pending | approve <username> | reject <username>            registrations waiting for approval
                          quit                                                        stop the Hub
                        """);
                    return;
                case "start":
                {
                    var words = rest.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
                    var minutes = 60;
                    if (words.IndexOf("--minutes") is var m and >= 0 && m + 1 < words.Count && int.TryParse(words[m + 1], out var parsed))
                    {
                        minutes = parsed;
                        words.RemoveRange(m, 2);
                    }
                    if (words.Count < 2) { Console.WriteLine("  start <section code> <problem> [<problem> …] [--minutes 60]"); return; }
                    var sectionId = await SectionIdAsync(sp, me, words[0]);
                    var db = sp.GetRequiredService<HasaLabDbContext>();
                    var activity = new Activity { TeacherId = me, Title = $"Lab {DateTime.Now:MMM d, h:mm tt}", DurationMinutes = minutes, CreatedAt = DateTime.UtcNow };
                    var order = 0;
                    foreach (var key in words.Skip(1))
                    {
                        var problem = await db.Problems.FirstOrDefaultAsync(x => x.ExternalKey == key || x.ExternalKey!.StartsWith(key + "-"))
                                      ?? throw new AccountException(ErrorCodes.NotFound, $"No problem \"{key}\". Run 'hasa-judge db status' to see the bank.");
                        activity.Problems.Add(new ActivityProblem { ProblemId = problem.ProblemId, Points = 10, SortOrder = ++order });
                    }
                    db.Activities.Add(activity);
                    await db.SaveChangesAsync();
                    var session = await sessions.StartAsync(me, activity.ActivityId, sectionId);
                    _sessionId = session.LabSessionId;
                    Console.WriteLine($"  Session started: {activity.Title}, {order} problem(s), {minutes} min. PIN {session.SessionPin}");
                    return;
                }
                case "lock":
                    await sessions.LockScreensAsync(me, Session(), rest.Length > 0 ? rest : null);
                    Console.WriteLine("  Screens locked.");
                    return;
                case "unlock":
                    await sessions.UnlockScreensAsync(me, Session());
                    Console.WriteLine("  Screens unlocked.");
                    return;
                case "say" or "warn" or "urgent" when rest.Length > 0:
                    await sessions.BroadcastAsync(me, Session(), rest,
                        command switch { "warn" => BroadcastSeverity.Warning, "urgent" => BroadcastSeverity.Urgent, _ => BroadcastSeverity.Info });
                    Console.WriteLine("  Sent.");
                    return;
                case "end":
                    await sessions.EndAsync(me, Session(), rest);
                    _sessionId = null;
                    Console.WriteLine("  Session ended.");
                    return;
                case "pending":
                {
                    var pending = await sp.GetRequiredService<AccountService>().GetPendingAsync(me);
                    if (pending.Count == 0) Console.WriteLine("  No registrations are waiting.");
                    foreach (var r in pending) Console.WriteLine($"  {r.Username,-16} {r.StudentNumber,-14} {r.Name,-30} {r.SectionCode}");
                    return;
                }
                case "approve" or "reject" when rest.Length > 0:
                {
                    var accounts = sp.GetRequiredService<AccountService>();
                    var entry = (await accounts.GetPendingAsync(me)).FirstOrDefault(r => string.Equals(r.Username, rest, StringComparison.OrdinalIgnoreCase))
                                ?? throw new AccountException(ErrorCodes.NotFound, $"No waiting registration \"{rest}\".");
                    if (command == "approve") await accounts.ApproveAsync(me, entry.UserId);
                    else await accounts.RejectAsync(me, entry.UserId);
                    Console.WriteLine($"  {(command == "approve" ? "Approved" : "Rejected")} {entry.Username}.");
                    return;
                }
                default:
                    Console.WriteLine("  Unknown command. Type 'help'.");
                    return;
            }
        }

        private int Session() => _sessionId ?? throw new AccountException(ErrorCodes.SessionNotFound, "No session is running. Use 'start' first.");
    }

    // ── Helpers ──────────────────────────────────────────────────────────────────────

    private static async Task<int> RunScopedAsync(WebApplication app, Func<IServiceProvider, Task> action)
    {
        await using var scope = app.Services.CreateAsyncScope();
        try
        {
            await action(scope.ServiceProvider);
            return 0;
        }
        catch (AccountException e)
        {
            Console.Error.WriteLine(e.Message);
            return 1;
        }
        catch (IOException e)
        {
            Console.Error.WriteLine(e.Message);
            return 1;
        }
    }

    /// <summary>The named teacher, or the only teacher when no name is given.</summary>
    private static async Task<int> TeacherIdAsync(IServiceProvider sp, string? username)
    {
        var db = sp.GetRequiredService<HasaLabDbContext>();
        var query = db.Teachers.AsQueryable();
        if (username is not null) query = query.Where(t => t.User.Username == username);
        var ids = await query.OrderBy(t => t.TeacherId).Select(t => t.TeacherId).Take(2).ToListAsync();
        return ids.Count switch
        {
            1 => ids[0],
            0 when username is not null => throw new AccountException(ErrorCodes.NotFound, $"No teacher \"{username}\"."),
            0 => throw new AccountException(ErrorCodes.NotFound, "No teacher account yet. Run: hasa-judge hub teacher <username> <password>"),
            _ => throw new AccountException(ErrorCodes.InvalidRequest, "There are several teachers. Add --teacher <username>."),
        };
    }

    private static async Task<int> SectionIdAsync(IServiceProvider sp, int teacherId, string code)
    {
        var db = sp.GetRequiredService<HasaLabDbContext>();
        return await db.Sections.Where(s => s.TeacherId == teacherId && s.Code == code).Select(s => (int?)s.SectionId).FirstOrDefaultAsync()
               ?? throw new AccountException(ErrorCodes.NotFound, $"No section \"{code}\" for this teacher.");
    }
}
