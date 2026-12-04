using System.Security.Claims;
using HasaLab.Core.Entities;
using HasaLab.Core.Enums;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace HasaLab.Hub.Security;

/// <summary>Claims in a HASA token, read by the Hub's endpoints and SignalR methods.</summary>
public static class HasaClaims
{
    public const string UserId = "sub";
    public const string Role = "role";
    public const string Name = "name";
    public const string TeacherId = "hasa_teacher";
    public const string MustChangePassword = "hasa_mcp";

    public static int GetUserId(this ClaimsPrincipal user) =>
        int.Parse(user.FindFirst(UserId)?.Value ?? throw new InvalidOperationException("Token has no user id."));

    public static int? GetTeacherId(this ClaimsPrincipal user) =>
        int.TryParse(user.FindFirst(TeacherId)?.Value, out var id) ? id : null;
}

/// <summary>Issues the 8-hour JWT of §3.3 (HMAC-SHA256 with the lab's DPAPI-protected key).</summary>
public sealed class TokenService(JwtKeyStore keys, IOptions<HubOptions> options, TimeProvider clock)
{
    public (string Token, DateTimeOffset ExpiresAt) Create(AppUser user, string displayName)
    {
        var now = clock.GetUtcNow();
        var expires = now + options.Value.TokenLifetime;
        var claims = new Dictionary<string, object>
        {
            [HasaClaims.UserId] = user.UserId.ToString(),
            [HasaClaims.Role] = user.Role.ToString(),
            [HasaClaims.Name] = displayName,
        };
        if (user.Teacher is { } teacher) claims[HasaClaims.TeacherId] = teacher.TeacherId.ToString();
        if (user.MustChangePassword) claims[HasaClaims.MustChangePassword] = "true";

        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = HubOptions.Issuer,
            Audience = HubOptions.Audience,
            Claims = claims,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(keys.Key), SecurityAlgorithms.HmacSha256),
        });
        return (token, expires);
    }

    public TokenValidationParameters ValidationParameters() => new()
    {
        ValidIssuer = HubOptions.Issuer,
        ValidAudience = HubOptions.Audience,
        IssuerSigningKey = new SymmetricSecurityKey(keys.Key),
        NameClaimType = HasaClaims.Name,
        RoleClaimType = HasaClaims.Role,
        ClockSkew = TimeSpan.FromMinutes(1),
    };

    public static string RoleName(UserRole role) => role.ToString();
}
