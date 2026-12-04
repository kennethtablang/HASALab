using HasaLab.Core.Enums;

namespace HasaLab.Protocol;

// REST contracts for accounts (§3, §15.4). Used by HASA Student in Home mode, before any live session.

/// <summary>POST /api/auth/register: student self-registration (§3.2).</summary>
public sealed record RegisterRequest(
    string StudentNumber,
    string LastName,
    string FirstName,
    string? MiddleInitial,
    string? Email,
    string? Username,
    string Password,
    string EnrollmentCode);

/// <summary>
/// <see cref="Status"/> is Active when the Student Number matched the section's class list (the student can sign
/// in now), otherwise Pending until the teacher approves (FR-T-24).
/// </summary>
public sealed record RegisterResponse(AccountStatus Status, string Username, string Message);

/// <summary>POST /api/auth/login. <see cref="Login"/> is a username or a Student Number (§3.3).</summary>
public sealed record LoginRequest(string Login, string Password, string? MachineName = null);

/// <summary>
/// The JWT is valid for 8 hours and must be kept in memory only, never written to disk on shared lab PCs (§3.3).
/// When <see cref="MustChangePassword"/> is true, the client must call change-password before anything else.
/// <see cref="ActiveOnMachine"/> names the PC this account is connected on right now, if any: HASA Student asks the
/// student before connecting, because connecting here disconnects that PC (§3.3 single active login).
/// </summary>
public sealed record LoginResponse(
    string AccessToken,
    DateTimeOffset ExpiresAt,
    bool MustChangePassword,
    UserRole Role,
    string DisplayName,
    string Username,
    string? ActiveOnMachine = null);

/// <summary>POST /api/auth/change-password.</summary>
public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

/// <summary>The body of every 4xx answer from the Hub: a message that is safe to show to the user.</summary>
public sealed record ApiError(string Code, string Message);

/// <summary>GET /api/hub: anonymous, so a client can check it found the right Hub.</summary>
public sealed record HubInfo(string LabName, string Version, int ProtocolVersion);

public static class ErrorCodes
{
    public const string InvalidCredentials = "invalid_credentials";
    public const string AccountPending = "account_pending";
    public const string AccountLocked = "account_locked";
    public const string AccountDisabled = "account_disabled";
    public const string WeakPassword = "weak_password";
    public const string InvalidRequest = "invalid_request";
    public const string EnrollmentClosed = "enrollment_closed";
    public const string Duplicate = "duplicate";
    public const string NotFound = "not_found";
    public const string SessionNotFound = "session_not_found";
    public const string NotInSection = "not_in_section";
}

/// <summary>Password rule of §3.2: at least 8 characters, with letters and numbers.</summary>
public static class PasswordRules
{
    public const int MinimumLength = 8;

    public static string? Problem(string? password) =>
        string.IsNullOrEmpty(password) || password.Length < MinimumLength
            ? $"Use at least {MinimumLength} characters."
            : !password.Any(char.IsLetter) || !password.Any(char.IsDigit)
                ? "Use both letters and numbers."
                : null;
}
