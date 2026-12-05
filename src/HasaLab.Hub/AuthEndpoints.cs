using HasaLab.Hub.Accounts;
using HasaLab.Hub.Security;
using HasaLab.Hub.Teaching;
using HasaLab.Protocol;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;

namespace HasaLab.Hub;

/// <summary>REST endpoints for Home mode (§15.4). Errors come back as <see cref="ApiError"/> with a user-safe message.</summary>
public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapHubEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/hub", (IOptions<HubOptions> options) =>
            new HubInfo(options.Value.LabName, typeof(AuthEndpoints).Assembly.GetName().Version?.ToString(3) ?? "0", LabHubRoutes.ProtocolVersion));

        // §18.3 lab-wide updates: the publisher's feed folder, read-only and anonymous (HASA Guard checks the signature
        // itself; only manifest.json, its .sig and plain package names directly in the folder are served).
        app.MapGet("/" + LabUpdateRoutes.Feed + "{name}", async (string name, LabUpdateService updates, CancellationToken ct) =>
            await updates.FeedFileAsync(name, ct) is { } path
                ? Results.File(path, name.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? "application/json" : "application/octet-stream",
                    enableRangeProcessing: false)
                : Results.NotFound());

        var auth = app.MapGroup("/api/auth");
        auth.MapPost("/register", (RegisterRequest request, AccountService accounts, CancellationToken ct) =>
            Run(() => accounts.RegisterStudentAsync(request, ct)));
        auth.MapPost("/login", (LoginRequest request, AccountService accounts, CancellationToken ct) =>
            Run(() => accounts.LoginAsync(request, ct)));
        auth.MapPost("/change-password", (ChangePasswordRequest request, HttpContext http, AccountService accounts, CancellationToken ct) =>
                Run(async () =>
                {
                    await accounts.ChangePasswordAsync(http.User.GetUserId(), request, ct);
                    return new { changed = true };
                }))
            .RequireAuthorization();

        // My Work (§15.4, FR-S-18–20): the signed-in student's returned work only.
        var work = app.MapGroup("/api/mywork").RequireAuthorization();
        work.MapGet("", (HttpContext http, ReviewService reviews, CancellationToken ct) =>
            Run(() => reviews.MyWorkAsync(StudentUserId(http), ct)));
        work.MapGet("/{submissionId:long}", (long submissionId, HttpContext http, ReviewService reviews, CancellationToken ct) =>
            Run(() => reviews.MyWorkDetailAsync(StudentUserId(http), submissionId, ct)));
        work.MapPost("/{submissionId:long}/clarify", (long submissionId, ClarifyRequest request, HttpContext http, ReviewService reviews, CancellationToken ct) =>
            Run(() => reviews.ClarifyAsync(StudentUserId(http), submissionId, request.Message ?? "", ct)));
        return app;
    }

    /// <summary>A student with a usable token (not one that must change its password first).</summary>
    private static int StudentUserId(HttpContext http)
    {
        if (http.User.FindFirst(HasaClaims.MustChangePassword) is not null)
            throw new AccountException(ErrorCodes.InvalidRequest, "Change your password first.", 403);
        if (http.User.FindFirst(HasaClaims.Role)?.Value != nameof(Core.Enums.UserRole.Student))
            throw new AccountException(ErrorCodes.NotFound, "My Work is for students.", 403);
        return http.User.GetUserId();
    }

    private static async Task<IResult> Run<T>(Func<Task<T>> action)
    {
        try
        {
            return Results.Ok(await action());
        }
        catch (AccountException e)
        {
            return Results.Json(new ApiError(e.Code, e.Message), statusCode: e.StatusCode);
        }
    }
}
