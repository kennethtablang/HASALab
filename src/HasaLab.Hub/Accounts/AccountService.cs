using HasaLab.Core.Entities;
using HasaLab.Core.Enums;
using HasaLab.Data;
using HasaLab.Hub.Security;
using HasaLab.Hub.Sessions;
using HasaLab.Protocol;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HasaLab.Hub.Accounts;

/// <summary>A rule was broken; <see cref="Exception.Message"/> is safe to show the user. Maps to <see cref="ApiError"/>.</summary>
public sealed class AccountException(string code, string message, int statusCode = 400) : Exception(message)
{
    public string Code { get; } = code;
    public int StatusCode { get; } = statusCode;
}

public sealed record PendingRegistration(int UserId, string Username, int StudentId, string StudentNumber, string Name, string SectionCode, DateTime RegisteredAt);

public sealed record ClassListRow(string StudentNumber, string LastName, string FirstName, string? MiddleInitial);

public sealed record ClassListImportResult(int Added, int Updated, int ActivatedRegistrations);

/// <summary>A teacher of this lab (FR-T-27).</summary>
public sealed record TeacherInfo(int TeacherId, string FullName, string Username, DateTime CreatedAt, AccountStatus Status);

/// <summary>A Teacher Invite Code the teacher made, and what became of it.</summary>
public sealed record TeacherInviteInfo(string Code, DateTime ExpiresAt, string? UsedBy)
{
    public bool IsUsed => UsedBy is not null;
}

/// <summary>
/// Accounts (§3, FR-T-24…27): student self-registration with Section Enrollment Codes, sign-in with lockout,
/// password changes and resets, teacher invites and registration approvals. Teacher operations take the teacher's
/// id and only touch that teacher's sections.
/// </summary>
public sealed class AccountService(
    HasaLabDbContext db,
    IPasswordHasher<AppUser> hasher,
    TokenService tokens,
    LabEvents events,
    ConnectionRegistry connections,
    IOptions<HubOptions> options,
    TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    // ── Student registration (§3.2) ──────────────────────────────────────────────────────────────

    public async Task<RegisterResponse> RegisterStudentAsync(RegisterRequest request, CancellationToken ct = default)
    {
        var number = Required(request.StudentNumber, "Student Number", 20);
        var last = Required(request.LastName, "Last name", 50);
        var first = Required(request.FirstName, "First name", 50);
        var middle = Optional(request.MiddleInitial, 3)?.TrimEnd('.');
        var email = Optional(request.Email, 150);
        var username = Optional(request.Username, 50) ?? number;
        CheckPassword(request.Password);

        var code = (request.EnrollmentCode ?? "").Trim().ToUpperInvariant();
        var section = await db.Sections.SingleOrDefaultAsync(s => s.EnrollmentCode == code, ct);
        if (section is null || !section.EnrollmentOpen)
            throw new AccountException(ErrorCodes.EnrollmentClosed, "That enrollment code is wrong or enrollment is closed. Check the code your instructor shows.");

        if (await db.Users.AnyAsync(u => u.Username == username, ct))
            throw new AccountException(ErrorCodes.Duplicate, $"The username \"{username}\" is taken. Choose another one.", 409);
        if (email is not null && await db.Users.AnyAsync(u => u.Email == email, ct))
            throw new AccountException(ErrorCodes.Duplicate, "That email address is already used by another account.", 409);

        var record = await db.Students.SingleOrDefaultAsync(s => s.SectionId == section.SectionId && s.StudentNumber == number, ct);
        if (record?.UserId is not null)
            throw new AccountException(ErrorCodes.Duplicate, "This Student Number already has an account. Sign in, or ask your instructor to reset your password.", 409);

        // On the class list → active at once and linked. Otherwise pending until the teacher approves (FR-T-24).
        var onClassList = record is not null;
        var user = new AppUser
        {
            Username = username,
            Email = email,
            Role = UserRole.Student,
            Status = onClassList ? AccountStatus.Active : AccountStatus.Pending,
            CreatedAt = Now,
        };
        user.PasswordHash = hasher.HashPassword(user, request.Password);
        record ??= db.Students.Add(new Student { SectionId = section.SectionId, StudentNumber = number }).Entity;
        if (!onClassList)
        {
            record.LastName = last;
            record.FirstName = first;
            record.MiddleInitial = middle;
        }
        record.User = user;
        await db.SaveChangesAsync(ct);

        if (!onClassList) events.RaiseRegistrationPending(section.TeacherId, user.UserId);
        return onClassList
            ? new RegisterResponse(AccountStatus.Active, username, "Your account is ready. You can sign in now.")
            : new RegisterResponse(AccountStatus.Pending, username,
                "Your account was created. Your Student Number isn't on the class list yet, so your instructor needs to approve it before you can sign in.");
    }

    // ── Sign-in (§3.3) ───────────────────────────────────────────────────────────────────────────

    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var login = (request.Login ?? "").Trim();
        var user = await db.Users.Include(u => u.Teacher).Include(u => u.Student)
            .SingleOrDefaultAsync(u => u.Username == login, ct);
        if (user is null)
        {
            // A Student Number signs in too, if it belongs to exactly one account.
            var byNumber = await db.Students.Where(s => s.StudentNumber == login && s.UserId != null)
                .Select(s => s.UserId!.Value).Distinct().OrderBy(id => id).Take(2).ToListAsync(ct);
            if (byNumber.Count == 1)
                user = await db.Users.Include(u => u.Teacher).Include(u => u.Student).SingleAsync(u => u.UserId == byNumber[0], ct);
        }

        if (user is null)
        {
            // Spend the same time as a real check, so response times don't reveal which usernames exist.
            hasher.VerifyHashedPassword(new AppUser(), DummyHash.Value, request.Password ?? "");
            throw InvalidCredentials();
        }
        if (user.LockoutEndAt is { } until && until > Now)
            throw new AccountException(ErrorCodes.AccountLocked,
                $"Too many wrong passwords. Try again in {Math.Max(1, (int)Math.Ceiling((until - Now).TotalMinutes))} minute(s), or ask your instructor to unlock your account.", 403);

        var check = hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password ?? "");
        if (check == PasswordVerificationResult.Failed)
        {
            user.FailedLoginCount++;
            if (user.FailedLoginCount >= options.Value.MaxFailedLogins)
            {
                user.FailedLoginCount = 0;
                user.LockoutEndAt = Now + options.Value.LockoutDuration;
            }
            await db.SaveChangesAsync(ct);
            throw InvalidCredentials();
        }

        switch (user.Status)
        {
            case AccountStatus.Pending:
                throw new AccountException(ErrorCodes.AccountPending, "Your account is waiting for your instructor's approval.", 403);
            case AccountStatus.Disabled:
                throw new AccountException(ErrorCodes.AccountDisabled, "This account is disabled. Ask your instructor.", 403);
            case AccountStatus.Locked:
                throw new AccountException(ErrorCodes.AccountLocked, "This account is locked. Ask your instructor to unlock it.", 403);
        }

        if (check == PasswordVerificationResult.SuccessRehashNeeded) user.PasswordHash = hasher.HashPassword(user, request.Password!);
        user.FailedLoginCount = 0;
        user.LockoutEndAt = null;
        user.LastLoginAt = Now;
        await db.SaveChangesAsync(ct);

        var name = user.Teacher?.FullName ?? user.Student?.DisplayName ?? user.Username;
        var (token, expires) = tokens.Create(user, name);
        var activeOn = connections.FindByUser(user.UserId) is { } live ? live.MachineName ?? "another computer" : null;
        return new LoginResponse(token, expires, user.MustChangePassword, user.Role, name, user.Username, activeOn);
    }

    public async Task ChangePasswordAsync(int userId, ChangePasswordRequest request, CancellationToken ct = default)
    {
        var user = await db.Users.SingleOrDefaultAsync(u => u.UserId == userId, ct) ?? throw NotFound("account");
        if (hasher.VerifyHashedPassword(user, user.PasswordHash, request.CurrentPassword ?? "") == PasswordVerificationResult.Failed)
            throw new AccountException(ErrorCodes.InvalidCredentials, "Your current password is wrong.", 401);
        CheckPassword(request.NewPassword);
        if (request.NewPassword == request.CurrentPassword)
            throw new AccountException(ErrorCodes.WeakPassword, "Choose a password different from the current one.");
        user.PasswordHash = hasher.HashPassword(user, request.NewPassword);
        user.MustChangePassword = false;
        await db.SaveChangesAsync(ct);
    }

    // ── Teachers (§3.2, FR-T-27) ─────────────────────────────────────────────────────────────────

    public Task<bool> HasAnyTeacherAsync(CancellationToken ct = default) => db.Teachers.AnyAsync(ct);

    /// <summary>The first-run setup wizard (§18.1): only works while there is no teacher yet.</summary>
    public async Task<Teacher> CreateFirstTeacherAsync(string username, string fullName, string password, CancellationToken ct = default)
    {
        if (await db.Teachers.AnyAsync(ct))
            throw new AccountException(ErrorCodes.Duplicate, "The first teacher account already exists. Use a Teacher Invite Code.", 409);
        return await CreateTeacherAsync(username, fullName, password, ct);
    }

    public async Task<string> CreateTeacherInviteAsync(int teacherId, TimeSpan? validFor = null, CancellationToken ct = default)
    {
        if (validFor is { } span && (span < TimeSpan.FromHours(1) || span > TimeSpan.FromDays(30)))
            throw new AccountException(ErrorCodes.InvalidRequest, "An invite can last from 1 hour to 30 days.");
        var invite = new TeacherInvite { InviteCode = Codes.Generate(10), CreatedBy = teacherId, ExpiresAt = Now + (validFor ?? TimeSpan.FromDays(7)) };
        db.TeacherInvites.Add(invite);
        await db.SaveChangesAsync(ct);
        return invite.InviteCode;
    }

    public async Task<List<TeacherInfo>> TeachersAsync(CancellationToken ct = default) =>
        await db.Teachers.AsNoTracking().OrderBy(t => t.FullName)
            .Select(t => new TeacherInfo(t.TeacherId, t.FullName, t.User.Username, t.CreatedAt, t.User.Status))
            .ToListAsync(ct);

    /// <summary>The invites this teacher made, newest first (used ones show who used them).</summary>
    public async Task<List<TeacherInviteInfo>> TeacherInvitesAsync(int teacherId, CancellationToken ct = default) =>
        await db.TeacherInvites.AsNoTracking().Where(i => i.CreatedBy == teacherId)
            .OrderByDescending(i => i.ExpiresAt)
            .Select(i => new TeacherInviteInfo(i.InviteCode, i.ExpiresAt, i.UsedByUserId == null ? null
                : db.Teachers.Where(t => t.UserId == i.UsedByUserId).Select(t => t.FullName + " (" + t.User.Username + ")").FirstOrDefault()))
            .ToListAsync(ct);

    /// <summary>Withdraws an unused invite; only the teacher who made it can.</summary>
    public async Task RevokeTeacherInviteAsync(int teacherId, string code, CancellationToken ct = default)
    {
        var invite = await db.TeacherInvites.SingleOrDefaultAsync(i => i.InviteCode == code && i.CreatedBy == teacherId, ct)
                     ?? throw new AccountException(ErrorCodes.NotFound, "That invite was not found.", 404);
        if (invite.UsedByUserId is not null) throw new AccountException(ErrorCodes.InvalidRequest, "That invite was already used.");
        db.TeacherInvites.Remove(invite);
        await db.SaveChangesAsync(ct);
    }

    public async Task<Teacher> RegisterTeacherAsync(string inviteCode, string username, string fullName, string password, CancellationToken ct = default)
    {
        var code = (inviteCode ?? "").Trim().ToUpperInvariant();
        var invite = await db.TeacherInvites.SingleOrDefaultAsync(i => i.InviteCode == code, ct);
        if (invite is null || invite.UsedByUserId is not null || invite.ExpiresAt <= Now)
            throw new AccountException(ErrorCodes.InvalidRequest, "That invite code is wrong, used or expired. Ask for a new one.");
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var teacher = await CreateTeacherAsync(username, fullName, password, ct);
        invite.UsedByUserId = teacher.UserId;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return teacher;
    }

    private async Task<Teacher> CreateTeacherAsync(string username, string fullName, string password, CancellationToken ct)
    {
        username = Required(username, "Username", 50);
        fullName = Required(fullName, "Full name", 100);
        CheckPassword(password);
        if (await db.Users.AnyAsync(u => u.Username == username, ct))
            throw new AccountException(ErrorCodes.Duplicate, $"The username \"{username}\" is taken.", 409);
        var user = new AppUser { Username = username, Role = UserRole.Teacher, Status = AccountStatus.Active, CreatedAt = Now };
        user.PasswordHash = hasher.HashPassword(user, password);
        var teacher = new Teacher { User = user, FullName = fullName, CreatedAt = Now };
        db.Teachers.Add(teacher);
        await db.SaveChangesAsync(ct);
        return teacher;
    }

    // ── Sections, enrollment codes and class lists (FR-T-02, FR-T-25) ────────────────────────────

    public async Task<Section> CreateSectionAsync(int teacherId, string code, string courseCode, string schoolYear, byte term, CancellationToken ct = default)
    {
        var section = new Section
        {
            TeacherId = teacherId,
            Code = Required(code, "Section code", 30),
            CourseCode = Required(courseCode, "Course code", 20),
            SchoolYear = Required(schoolYear, "School year", 9),
            Term = term,
            EnrollmentCode = await NewEnrollmentCodeAsync(ct),
            EnrollmentOpen = true,
        };
        db.Sections.Add(section);
        await db.SaveChangesAsync(ct);
        return section;
    }

    public async Task<string> RegenerateEnrollmentCodeAsync(int teacherId, int sectionId, CancellationToken ct = default)
    {
        var section = await OwnSectionAsync(teacherId, sectionId, ct);
        section.EnrollmentCode = await NewEnrollmentCodeAsync(ct);
        await db.SaveChangesAsync(ct);
        return section.EnrollmentCode;
    }

    public async Task SetEnrollmentOpenAsync(int teacherId, int sectionId, bool open, CancellationToken ct = default)
    {
        (await OwnSectionAsync(teacherId, sectionId, ct)).EnrollmentOpen = open;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Adds or updates class-list records. A pending registration whose Student Number appears on the imported list
    /// is approved automatically (§3.2: on the class list = active).
    /// </summary>
    public async Task<ClassListImportResult> ImportClassListAsync(int teacherId, int sectionId, IEnumerable<ClassListRow> rows, CancellationToken ct = default)
    {
        await OwnSectionAsync(teacherId, sectionId, ct);
        var existing = await db.Students.Include(s => s.User).Where(s => s.SectionId == sectionId)
            .ToDictionaryAsync(s => s.StudentNumber, StringComparer.OrdinalIgnoreCase, ct);
        int added = 0, updated = 0, activated = 0;
        foreach (var row in rows)
        {
            var number = Required(row.StudentNumber, "Student Number", 20);
            if (!existing.TryGetValue(number, out var student))
            {
                student = db.Students.Add(new Student { SectionId = sectionId, StudentNumber = number }).Entity;
                existing[number] = student;
                added++;
            }
            else
            {
                updated++;
            }
            student.LastName = Required(row.LastName, "Last name", 50);
            student.FirstName = Required(row.FirstName, "First name", 50);
            student.MiddleInitial = Optional(row.MiddleInitial, 3)?.TrimEnd('.');
            student.IsActive = true;
            if (student.User is { Status: AccountStatus.Pending } pending)
            {
                pending.Status = AccountStatus.Active;
                activated++;
            }
        }
        await db.SaveChangesAsync(ct);
        return new ClassListImportResult(added, updated, activated);
    }

    // ── Approvals (FR-T-24) ──────────────────────────────────────────────────────────────────────

    public Task<List<PendingRegistration>> GetPendingAsync(int teacherId, CancellationToken ct = default) =>
        db.Students
            .Where(s => s.Section.TeacherId == teacherId && s.User != null && s.User.Status == AccountStatus.Pending)
            .OrderBy(s => s.User!.CreatedAt)
            .Select(s => new PendingRegistration(s.User!.UserId, s.User.Username, s.StudentId, s.StudentNumber,
                s.LastName + ", " + s.FirstName, s.Section.Code, s.User.CreatedAt))
            .ToListAsync(ct);

    public async Task ApproveAsync(int teacherId, int userId, CancellationToken ct = default)
    {
        var (user, _) = await OwnPendingAsync(teacherId, userId, ct);
        user.Status = AccountStatus.Active;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Deletes the pending account and the record its registration created.</summary>
    public async Task RejectAsync(int teacherId, int userId, CancellationToken ct = default)
    {
        var (user, record) = await OwnPendingAsync(teacherId, userId, ct);
        db.Students.Remove(record);
        db.Users.Remove(user);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// The student registered with a mistyped Student Number: attach the account to the right (unclaimed) class-list
    /// record instead, drop the record the registration created, and activate the account.
    /// </summary>
    public async Task LinkAsync(int teacherId, int userId, int classListStudentId, CancellationToken ct = default)
    {
        var (user, temporary) = await OwnPendingAsync(teacherId, userId, ct);
        var target = await db.Students.Include(s => s.Section)
            .SingleOrDefaultAsync(s => s.StudentId == classListStudentId && s.Section.TeacherId == teacherId, ct)
            ?? throw NotFound("class-list record");
        if (target.UserId is not null)
            throw new AccountException(ErrorCodes.Duplicate, "That class-list record already has an account.", 409);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        temporary.UserId = null;
        db.Students.Remove(temporary);
        await db.SaveChangesAsync(ct);
        target.UserId = user.UserId;
        user.Status = AccountStatus.Active;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    // ── Account management (FR-T-26) ─────────────────────────────────────────────────────────────

    /// <summary>Sets a temporary password; the student must change it at the next sign-in. Returns it to show the teacher.</summary>
    public async Task<string> ResetPasswordAsync(int teacherId, int userId, CancellationToken ct = default)
    {
        var user = await OwnStudentUserAsync(teacherId, userId, ct);
        var temporary = Codes.TemporaryPassword();
        user.PasswordHash = hasher.HashPassword(user, temporary);
        user.MustChangePassword = true;
        user.FailedLoginCount = 0;
        user.LockoutEndAt = null;
        await db.SaveChangesAsync(ct);
        return temporary;
    }

    public async Task UnlockAsync(int teacherId, int userId, CancellationToken ct = default)
    {
        var user = await OwnStudentUserAsync(teacherId, userId, ct);
        user.FailedLoginCount = 0;
        user.LockoutEndAt = null;
        if (user.Status == AccountStatus.Locked) user.Status = AccountStatus.Active;
        await db.SaveChangesAsync(ct);
    }

    public async Task SetDisabledAsync(int teacherId, int userId, bool disabled, CancellationToken ct = default)
    {
        var user = await OwnStudentUserAsync(teacherId, userId, ct);
        user.Status = disabled ? AccountStatus.Disabled : AccountStatus.Active;
        await db.SaveChangesAsync(ct);
    }

    // ── Helpers ──────────────────────────────────────────────────────────────────────────────────

    private static readonly Lazy<string> DummyHash = new(() => new PasswordHasher<AppUser>().HashPassword(new AppUser(), "not-a-real-password-1"));

    private static AccountException InvalidCredentials() =>
        new(ErrorCodes.InvalidCredentials, "Wrong username or password.", 401);

    private static AccountException NotFound(string what) => new(ErrorCodes.NotFound, $"That {what} was not found.", 404);

    private static void CheckPassword(string? password)
    {
        if (PasswordRules.Problem(password) is { } problem) throw new AccountException(ErrorCodes.WeakPassword, problem);
    }

    private static string Required(string? value, string field, int maxLength) =>
        Optional(value, maxLength) ?? throw new AccountException(ErrorCodes.InvalidRequest, $"{field} is required.");

    private static string? Optional(string? value, int maxLength)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed)) return null;
        return trimmed.Length <= maxLength
            ? trimmed
            : throw new AccountException(ErrorCodes.InvalidRequest, $"\"{trimmed[..Math.Min(20, trimmed.Length)]}…\" is too long (at most {maxLength} characters).");
    }

    private async Task<string> NewEnrollmentCodeAsync(CancellationToken ct)
    {
        while (true)
        {
            var code = Codes.Generate(8);
            if (!await db.Sections.AnyAsync(s => s.EnrollmentCode == code, ct)) return code;
        }
    }

    private async Task<Section> OwnSectionAsync(int teacherId, int sectionId, CancellationToken ct) =>
        await db.Sections.SingleOrDefaultAsync(s => s.SectionId == sectionId && s.TeacherId == teacherId, ct) ?? throw NotFound("section");

    private async Task<(AppUser User, Student Record)> OwnPendingAsync(int teacherId, int userId, CancellationToken ct)
    {
        var record = await db.Students.Include(s => s.User).Include(s => s.Section)
            .SingleOrDefaultAsync(s => s.UserId == userId && s.Section.TeacherId == teacherId && s.User!.Status == AccountStatus.Pending, ct)
            ?? throw NotFound("pending registration");
        return (record.User!, record);
    }

    private async Task<AppUser> OwnStudentUserAsync(int teacherId, int userId, CancellationToken ct) =>
        await db.Users.SingleOrDefaultAsync(u => u.UserId == userId && u.Role == UserRole.Student && u.Student!.Section.TeacherId == teacherId, ct)
        ?? throw NotFound("student account");
}
