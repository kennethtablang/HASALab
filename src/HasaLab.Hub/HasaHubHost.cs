using HasaLab.Core.Entities;
using HasaLab.Data;
using HasaLab.Hub.Accounts;
using HasaLab.Hub.Judging;
using HasaLab.Judge;
using HasaLab.Judge.Toolchains;
using HasaLab.Hub.Security;
using HasaLab.Hub.Sessions;
using HasaLab.Protocol;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HasaLab.Hub;

/// <summary>
/// Builds the embedded HASA Hub (§12.8): Kestrel + SignalR + JWT sign-in + UDP discovery over HasaLabDb.
/// HASA Console starts it in the background with <c>await hub.StartAsync()</c>; <c>hasa-judge hub</c> runs it alone.
/// </summary>
public static class HasaHubHost
{
    /// <param name="configure">Extra setup, e.g. <c>b => b.WebHost.UseTestServer()</c> in tests or the Console's own services.</param>
    public static WebApplication Build(HubOptions hubOptions, Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls(hubOptions.Urls);
        var services = builder.Services;
        // Keep the log readable: no per-query SQL, and a student's wrong PIN (HubException) isn't an error.
        builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.Warning);
        builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
        // HubErrorLogFilter logs real hub errors; the dispatcher would also log every student-safe HubException.
        builder.Logging.AddFilter("Microsoft.AspNetCore.SignalR.Internal.DefaultHubDispatcher", LogLevel.None);

        services.AddSingleton(Options.Create(hubOptions));
        services.AddSingleton(TimeProvider.System);
        services.AddDbContextFactory<HasaLabDbContext>(o => o.UseSqlServer(hubOptions.ConnectionString));
        services.AddScoped(sp => sp.GetRequiredService<IDbContextFactory<HasaLabDbContext>>().CreateDbContext());

        services.AddSingleton<ISecretProtector, DpapiSecretProtector>();
        services.AddSingleton<JwtKeyStore>();
        services.AddSingleton<LabSecretStore>();
        services.AddSingleton<TokenService>();
        services.AddSingleton<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();
        services.AddSingleton<LabEvents>();
        services.AddSingleton<ConnectionRegistry>();
        services.AddSingleton<LiveSessionState>();
        services.AddSingleton<SessionClockService>();
        services.AddHostedService(sp => sp.GetRequiredService<SessionClockService>());
        services.AddScoped<AccountService>();
        services.AddScoped<SessionService>();
        // Teacher side (HASA Console)
        services.AddScoped<HasaLab.Hub.Teaching.ClassroomService>();
        services.AddScoped<HasaLab.Hub.Teaching.ActivityService>();
        services.AddScoped<HasaLab.Hub.Teaching.ProblemCatalog>();
        services.AddScoped<HasaLab.Hub.Teaching.ProblemEditor>();
        services.AddScoped<HasaLab.Hub.Teaching.GradebookService>();
        services.AddScoped<HasaLab.Hub.Teaching.MonitorService>();
        services.AddScoped<HasaLab.Hub.Teaching.AnalyticsService>();
        services.AddScoped<HasaLab.Hub.Teaching.RubricService>();
        services.AddScoped<HasaLab.Hub.Teaching.ReviewService>();
        services.AddScoped<HasaLab.Hub.Teaching.LabUpdateService>();
        services.AddSingleton<EvaluationService>();
        services.AddHostedService(sp => sp.GetRequiredService<EvaluationService>());

        // HASA Judge (§13.6): the built-in compilers on this PC, N parallel workers, and the official judging pipeline.
        services.AddSingleton(_ => hubOptions.Judge);
        services.AddSingleton(sp => ToolchainLocator.Load(hubOptions.ToolchainsPath));
        services.AddSingleton(sp => new RunnerFactory(sp.GetRequiredService<ToolchainLocator>(), sp.GetRequiredService<JudgeOptions>()));
        services.AddSingleton(sp => new JudgeEngine(sp.GetRequiredService<RunnerFactory>(), sp.GetRequiredService<JudgeOptions>()));
        services.AddSingleton(sp => new JudgeService(sp.GetRequiredService<JudgeEngine>(), sp.GetRequiredService<JudgeOptions>(),
            sp.GetRequiredService<ILogger<JudgeService>>()));
        services.AddHostedService(sp => sp.GetRequiredService<JudgeService>());
        services.AddSingleton<SubmissionService>();
        services.AddHostedService(sp => sp.GetRequiredService<SubmissionService>());

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<TokenService>((o, tokens) =>
            {
                o.MapInboundClaims = false;   // keep "sub"/"role" as issued
                o.TokenValidationParameters = tokens.ValidationParameters();
                o.Events = new JwtBearerEvents
                {
                    // Browsers' WebSocket API can't set headers, so SignalR sends the token in the query string.
                    OnMessageReceived = ctx =>
                    {
                        var token = ctx.Request.Query["access_token"];
                        if (!string.IsNullOrEmpty(token) && ctx.HttpContext.Request.Path.StartsWithSegments(LabHubRoutes.Hub))
                            ctx.Token = token;
                        return Task.CompletedTask;
                    },
                };
            });
        services.AddAuthorization();
        services.AddSignalR(o =>
        {
            o.AddFilter<HubErrorLogFilter>();
            o.MaximumReceiveMessageSize = 512 * 1024;   // code + output fit easily; anything bigger is refused
            o.EnableDetailedErrors = false;            // only HubException messages reach students
        })
        // Same wire format as HASA Student: enums as names ("Python"), so either side can read the other's payloads.
        .AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
        services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));

        if (hubOptions.EnableDiscovery)
        {
            services.AddSingleton<UdpDiscoveryResponder>();
            services.AddHostedService(sp => sp.GetRequiredService<UdpDiscoveryResponder>());
        }

        configure?.Invoke(builder);

        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapHubEndpoints();
        app.MapHub<LabHub>(LabHubRoutes.Hub).RequireAuthorization();
        return app;
    }
}
