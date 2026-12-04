using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using HasaLab.Core.Content;
using HasaLab.Core.Entities;
using HasaLab.Data;
using HasaLab.Data.Import;
using HasaLab.Hub.Accounts;
using HasaLab.Protocol;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

[assembly: AssemblyFixture(typeof(HasaLab.Hub.Tests.HubFixture))]

namespace HasaLab.Hub.Tests;

/// <summary>
/// A real HASA Hub on an in-memory test server over a throwaway LocalDB database (migrated, with the problem bank
/// imported), plus helpers to call it like HASA Student does. Skipped on machines without LocalDB.
/// </summary>
public sealed class HubFixture : IAsyncLifetime
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public string ConnectionString { get; } =
        Environment.GetEnvironmentVariable("HASA_TEST_DB") is { Length: > 0 } custom
            ? custom
            : $@"Server=(localdb)\MSSQLLocalDB;Database=HasaHubTest_{Guid.NewGuid():N};Trusted_Connection=True;TrustServerCertificate=True";

    public bool IsAvailable { get; private set; }
    private string? _unavailableReason;
    private WebApplication? _app;

    public TestServer Server => (TestServer)_app!.Services.GetRequiredService<Microsoft.AspNetCore.Hosting.Server.IServer>();
    public IServiceProvider Services => _app!.Services;

    public void RequireHub() => Assert.SkipUnless(IsAvailable, $"No test database: {_unavailableReason}");

    public async ValueTask InitializeAsync()
    {
        try
        {
            await using (var db = HasaLabDatabase.CreateContext(ConnectionString))
            {
                await HasaLabDatabase.MigrateAsync(db);
                await ContentImporter.ImportAsync(db, ProblemBank.Load(ProblemBank.FindRoot()!));
            }
            _app = HasaHubHost.Build(new HubOptions { ConnectionString = ConnectionString, EnableDiscovery = false, LabName = "Test Lab" },
                b => b.WebHost.UseTestServer());
            await _app.StartAsync();
            IsAvailable = true;
        }
        catch (SqlException e)
        {
            _unavailableReason = e.Message;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_app is not null) await _app.DisposeAsync();
        if (!IsAvailable) return;
        await using var db = HasaLabDatabase.CreateContext(ConnectionString);
        await db.Database.EnsureDeletedAsync();
    }

    public HttpClient Http() => Server.CreateClient();

    /// <summary>Runs <paramref name="action"/> with a fresh scope, like one HASA Console operation.</summary>
    public async Task<T> WithAccountsAsync<T>(Func<AccountService, HasaLabDbContext, Task<T>> action)
    {
        await using var scope = Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<AccountService>(), scope.ServiceProvider.GetRequiredService<HasaLabDbContext>());
    }

    public async Task<T> WithServiceAsync<TService, T>(Func<TService, Task<T>> action) where TService : notnull
    {
        await using var scope = Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<TService>());
    }

    public async Task<HttpResponseMessage> PostAsync<T>(string route, T body, string? token = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, route) { Content = JsonContent.Create(body, options: Json) };
        if (token is not null) request.Headers.Authorization = new("Bearer", token);
        return await Http().SendAsync(request);
    }

    public async Task<LoginResponse> LoginAsync(string login, string password)
    {
        var response = await PostAsync("/api/auth/login", new LoginRequest(login, password));
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<LoginResponse>(Json))!;
    }

    public static async Task<ApiError> ErrorAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ApiError>(Json))!;

    public HubConnection Connect(string? token) =>
        new HubConnectionBuilder()
            .WithUrl(new Uri(Server.BaseAddress, LabHubRoutes.Hub.TrimStart('/')), o =>
            {
                o.HttpMessageHandlerFactory = _ => Server.CreateHandler();
                o.Transports = HttpTransportType.LongPolling;
                o.AccessTokenProvider = () => Task.FromResult(token);
            })
            .AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
            .Build();

    /// <summary>A teacher (with a sign-in) and one open section. <paramref name="tag"/> keeps test data apart.</summary>
    public async Task<(Teacher Teacher, Section Section)> CreateTeacherAsync(string tag)
    {
        return await WithAccountsAsync(async (accounts, db) =>
        {
            var user = new AppUser { Username = "teacher-" + tag, Role = Core.Enums.UserRole.Teacher, Status = Core.Enums.AccountStatus.Active, CreatedAt = DateTime.UtcNow };
            user.PasswordHash = new Microsoft.AspNetCore.Identity.PasswordHasher<AppUser>().HashPassword(user, "Teacher123");
            var teacher = new Teacher { User = user, FullName = "Teacher " + tag, CreatedAt = DateTime.UtcNow };
            db.Teachers.Add(teacher);
            await db.SaveChangesAsync();
            var section = await accounts.CreateSectionAsync(teacher.TeacherId, "BSIT-" + tag, "IT1908", "2026-2027", 1);
            return (teacher, section);
        });
    }

    public RegisterRequest Registration(string number, string enrollmentCode, string? username = null, string password = "secret123") =>
        new(number, "Dela Cruz", "Juan", "P", null, username, password, enrollmentCode);
}
