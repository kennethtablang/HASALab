using HasaLab.Hub.Accounts;
using HasaLab.Hub.Security;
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
        return app;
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
