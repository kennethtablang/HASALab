using System.Net;
using System.Net.Http.Json;
using HasaLab.Core.Enums;
using HasaLab.Hub.Accounts;
using HasaLab.Protocol;
using Microsoft.EntityFrameworkCore;

namespace HasaLab.Hub.Tests;

public class RegistrationTests(HubFixture hub)
{
    [Fact]
    public async Task A_student_on_the_class_list_is_active_at_once_and_can_sign_in_by_username_or_number()
    {
        hub.RequireHub();
        var (teacher, section) = await hub.CreateTeacherAsync("R1");
        await hub.WithAccountsAsync((a, _) => a.ImportClassListAsync(teacher.TeacherId, section.SectionId,
            [new ClassListRow("R1-0001", "Dela Cruz", "Juan", "P")]));

        var response = await hub.PostAsync("/api/auth/register", hub.Registration("R1-0001", section.EnrollmentCode.ToLowerInvariant(), "juan-r1"));
        var result = (await response.Content.ReadFromJsonAsync<RegisterResponse>(HubFixture.Json))!;
        Assert.Equal(AccountStatus.Active, result.Status);

        var byUsername = await hub.LoginAsync("juan-r1", "secret123");
        Assert.Equal((UserRole.Student, "Dela Cruz, Juan P."), (byUsername.Role, byUsername.DisplayName));
        Assert.False(byUsername.MustChangePassword);
        Assert.InRange(byUsername.ExpiresAt - DateTimeOffset.UtcNow, TimeSpan.FromHours(7.9), TimeSpan.FromHours(8.1));

        var byNumber = await hub.LoginAsync("R1-0001", "secret123");
        Assert.Equal("juan-r1", byNumber.Username);
    }

    [Fact]
    public async Task Someone_not_on_the_list_waits_for_approval()
    {
        hub.RequireHub();
        var (teacher, section) = await hub.CreateTeacherAsync("R2");
        var result = await (await hub.PostAsync("/api/auth/register", hub.Registration("R2-0009", section.EnrollmentCode)))
            .Content.ReadFromJsonAsync<RegisterResponse>(HubFixture.Json);
        Assert.Equal(AccountStatus.Pending, result!.Status);
        Assert.Equal("R2-0009", result.Username);   // username defaults to the Student Number

        var refused = await hub.PostAsync("/api/auth/login", new LoginRequest("R2-0009", "secret123"));
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.Equal(ErrorCodes.AccountPending, (await HubFixture.ErrorAsync(refused)).Code);

        var pending = await hub.WithAccountsAsync((a, _) => a.GetPendingAsync(teacher.TeacherId));
        var entry = Assert.Single(pending);
        Assert.Equal(("R2-0009", "BSIT-R2"), (entry.StudentNumber, entry.SectionCode));

        await hub.WithAccountsAsync(async (a, _) => { await a.ApproveAsync(teacher.TeacherId, entry.UserId); return 0; });
        await hub.LoginAsync("R2-0009", "secret123");
    }

    [Fact]
    public async Task Importing_the_class_list_later_activates_a_pending_registration()
    {
        hub.RequireHub();
        var (teacher, section) = await hub.CreateTeacherAsync("R3");
        await hub.PostAsync("/api/auth/register", hub.Registration("R3-0005", section.EnrollmentCode));

        var csv = ClassListCsv.Parse("Student No.,Last Name,First Name,MI\nR3-0005,Reyes,Ana,M.\nR3-0006,Santos,Kim,\n");
        Assert.Empty(csv.Problems);
        var import = await hub.WithAccountsAsync((a, _) => a.ImportClassListAsync(teacher.TeacherId, section.SectionId, csv.Rows));

        Assert.Equal(new ClassListImportResult(Added: 1, Updated: 1, ActivatedRegistrations: 1), import);
        var login = await hub.LoginAsync("R3-0005", "secret123");
        Assert.Equal("Reyes, Ana M.", login.DisplayName);   // the official class-list name wins
    }

    [Fact]
    public async Task A_mistyped_number_can_be_linked_to_the_right_record()
    {
        hub.RequireHub();
        var (teacher, section) = await hub.CreateTeacherAsync("R4");
        await hub.WithAccountsAsync((a, _) => a.ImportClassListAsync(teacher.TeacherId, section.SectionId, [new ClassListRow("R4-0001", "Lim", "Bea", null)]));
        await hub.PostAsync("/api/auth/register", hub.Registration("R4-O001", section.EnrollmentCode, "bea-r4"));   // letter O, not zero

        await hub.WithAccountsAsync(async (a, db) =>
        {
            var pending = Assert.Single(await a.GetPendingAsync(teacher.TeacherId));
            var record = await db.Students.SingleAsync(s => s.SectionId == section.SectionId && s.StudentNumber == "R4-0001");
            await a.LinkAsync(teacher.TeacherId, pending.UserId, record.StudentId);
            return 0;
        });

        var login = await hub.LoginAsync("R4-0001", "secret123");
        Assert.Equal(("bea-r4", "Lim, Bea"), (login.Username, login.DisplayName));
        await hub.WithAccountsAsync(async (_, db) =>
        {
            Assert.False(await db.Students.AnyAsync(s => s.StudentNumber == "R4-O001"));
            return 0;
        });
    }

    [Fact]
    public async Task Optional_fields_may_be_left_out_of_the_json()
    {
        hub.RequireHub();
        var (_, section) = await hub.CreateTeacherAsync("R6");
        var json = $$"""{"studentNumber":"R6-1","lastName":"Uy","firstName":"Lea","password":"secret123","enrollmentCode":"{{section.EnrollmentCode}}"}""";
        var response = await hub.Http().PostAsync("/api/auth/register", new StringContent(json, System.Text.Encoding.UTF8, "application/json"));
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
    }

    [Theory]
    [InlineData("short1", ErrorCodes.WeakPassword)]
    [InlineData("lettersonly", ErrorCodes.WeakPassword)]
    [InlineData("1234567890", ErrorCodes.WeakPassword)]
    public async Task Passwords_need_eight_characters_with_letters_and_numbers(string password, string code)
    {
        hub.RequireHub();
        var (_, section) = await hub.CreateTeacherAsync("PW" + password.Length + password[0]);
        var response = await hub.PostAsync("/api/auth/register", hub.Registration("PW-" + password, section.EnrollmentCode, password: password));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(code, (await HubFixture.ErrorAsync(response)).Code);
    }

    [Fact]
    public async Task Wrong_or_closed_enrollment_codes_and_duplicates_are_refused()
    {
        hub.RequireHub();
        var (teacher, section) = await hub.CreateTeacherAsync("R5");

        var wrong = await hub.PostAsync("/api/auth/register", hub.Registration("R5-1", "NOPE1234"));
        Assert.Equal(ErrorCodes.EnrollmentClosed, (await HubFixture.ErrorAsync(wrong)).Code);

        Assert.True((await hub.PostAsync("/api/auth/register", hub.Registration("R5-1", section.EnrollmentCode))).IsSuccessStatusCode);
        var again = await hub.PostAsync("/api/auth/register", hub.Registration("R5-1", section.EnrollmentCode, "other-name"));
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);

        await hub.WithAccountsAsync(async (a, _) => { await a.SetEnrollmentOpenAsync(teacher.TeacherId, section.SectionId, false); return 0; });
        var closed = await hub.PostAsync("/api/auth/register", hub.Registration("R5-2", section.EnrollmentCode));
        Assert.Equal(ErrorCodes.EnrollmentClosed, (await HubFixture.ErrorAsync(closed)).Code);
    }
}

public class SignInTests(HubFixture hub)
{
    private async Task<int> ActiveStudentAsync(string tag)
    {
        var (teacher, section) = await hub.CreateTeacherAsync(tag);
        await hub.WithAccountsAsync((a, _) => a.ImportClassListAsync(teacher.TeacherId, section.SectionId, [new ClassListRow(tag + "-1", "Go", "Ed", null)]));
        await hub.PostAsync("/api/auth/register", hub.Registration(tag + "-1", section.EnrollmentCode, "ed-" + tag));
        return teacher.TeacherId;
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account_until_the_teacher_unlocks_it()
    {
        hub.RequireHub();
        var teacherId = await ActiveStudentAsync("L1");
        for (var i = 0; i < 5; i++)
        {
            var wrong = await hub.PostAsync("/api/auth/login", new LoginRequest("ed-L1", "wrong-pass1"));
            Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        }
        var locked = await hub.PostAsync("/api/auth/login", new LoginRequest("ed-L1", "secret123"));
        Assert.Equal(ErrorCodes.AccountLocked, (await HubFixture.ErrorAsync(locked)).Code);

        await hub.WithAccountsAsync(async (a, db) =>
        {
            var user = await db.Users.SingleAsync(u => u.Username == "ed-L1");
            await a.UnlockAsync(teacherId, user.UserId);
            return 0;
        });
        await hub.LoginAsync("ed-L1", "secret123");
    }

    [Fact]
    public async Task Unknown_users_and_wrong_passwords_get_the_same_answer()
    {
        hub.RequireHub();
        await ActiveStudentAsync("L2");
        var unknown = await HubFixture.ErrorAsync(await hub.PostAsync("/api/auth/login", new LoginRequest("nobody-here", "secret123")));
        var wrong = await HubFixture.ErrorAsync(await hub.PostAsync("/api/auth/login", new LoginRequest("ed-L2", "secret999")));
        Assert.Equal(unknown, wrong);
    }

    [Fact]
    public async Task A_reset_password_must_be_changed_before_connecting()
    {
        hub.RequireHub();
        var teacherId = await ActiveStudentAsync("L3");
        var temporary = await hub.WithAccountsAsync(async (a, db) =>
            await a.ResetPasswordAsync(teacherId, (await db.Users.SingleAsync(u => u.Username == "ed-L3")).UserId));
        Assert.Null(PasswordRules.Problem(temporary));

        var first = await hub.LoginAsync("ed-L3", temporary);
        Assert.True(first.MustChangePassword);

        await using (var connection = hub.Connect(first.AccessToken))
        {
            await connection.StartAsync();
            await Task.Delay(500);
            Assert.NotEqual(Microsoft.AspNetCore.SignalR.Client.HubConnectionState.Connected, connection.State);
        }

        var weak = await hub.PostAsync("/api/auth/change-password", new ChangePasswordRequest(temporary, "short"), first.AccessToken);
        Assert.Equal(ErrorCodes.WeakPassword, (await HubFixture.ErrorAsync(weak)).Code);
        var changed = await hub.PostAsync("/api/auth/change-password", new ChangePasswordRequest(temporary, "newpass2026"), first.AccessToken);
        Assert.True(changed.IsSuccessStatusCode);

        var second = await hub.LoginAsync("ed-L3", "newpass2026");
        Assert.False(second.MustChangePassword);
    }

    [Fact]
    public async Task Change_password_requires_a_token()
    {
        hub.RequireHub();
        var response = await hub.PostAsync("/api/auth/change-password", new ChangePasswordRequest("a", "b"));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_disabled_account_cannot_sign_in()
    {
        hub.RequireHub();
        var teacherId = await ActiveStudentAsync("L4");
        await hub.WithAccountsAsync(async (a, db) =>
        {
            await a.SetDisabledAsync(teacherId, (await db.Users.SingleAsync(u => u.Username == "ed-L4")).UserId, true);
            return 0;
        });
        var refused = await hub.PostAsync("/api/auth/login", new LoginRequest("ed-L4", "secret123"));
        Assert.Equal(ErrorCodes.AccountDisabled, (await HubFixture.ErrorAsync(refused)).Code);
    }
}

public class TeacherAccountTests(HubFixture hub)
{
    [Fact]
    public async Task Invites_are_single_use()
    {
        hub.RequireHub();
        var (teacher, _) = await hub.CreateTeacherAsync("T1");
        var code = await hub.WithAccountsAsync((a, _) => a.CreateTeacherInviteAsync(teacher.TeacherId));
        Assert.Equal(10, code.Length);

        var co = await hub.WithAccountsAsync((a, _) => a.RegisterTeacherAsync(code, "co-teacher-t1", "Mr. Co", "Teach2026"));
        Assert.True(co.TeacherId > 0);
        var login = await hub.LoginAsync("co-teacher-t1", "Teach2026");
        Assert.Equal(UserRole.Teacher, login.Role);

        await Assert.ThrowsAsync<AccountException>(() =>
            hub.WithAccountsAsync((a, _) => a.RegisterTeacherAsync(code, "co-teacher-t1b", "Ms. Again", "Teach2026")));
    }

    [Fact]
    public async Task The_first_teacher_can_only_be_created_once()
    {
        hub.RequireHub();
        await hub.CreateTeacherAsync("T2");
        var e = await Assert.ThrowsAsync<AccountException>(() =>
            hub.WithAccountsAsync((a, _) => a.CreateFirstTeacherAsync("sneaky", "Not Me", "Teach2026")));
        Assert.Equal(ErrorCodes.Duplicate, e.Code);
    }

    [Fact]
    public async Task Teachers_only_manage_their_own_sections()
    {
        hub.RequireHub();
        var (_, mine) = await hub.CreateTeacherAsync("T3");
        var (other, _) = await hub.CreateTeacherAsync("T4");
        var e = await Assert.ThrowsAsync<AccountException>(() =>
            hub.WithAccountsAsync((a, _) => a.RegenerateEnrollmentCodeAsync(other.TeacherId, mine.SectionId)));
        Assert.Equal(ErrorCodes.NotFound, e.Code);
    }
}

public class ClassListCsvTests
{
    [Fact]
    public void Reads_headerless_semicolon_files_and_quoted_names()
    {
        var result = ClassListCsv.Parse("2026-001;\"Dela Cruz\";Juan;Pedro\r\n2026-002;Reyes;Ana;\r\n\r\n");
        Assert.Empty(result.Problems);
        Assert.Equal([new("2026-001", "Dela Cruz", "Juan", "P"), new ClassListRow("2026-002", "Reyes", "Ana", null)], result.Rows);
    }

    [Fact]
    public void Reads_a_single_name_column()
    {
        var result = ClassListCsv.Parse("ID Number,Name\n2026-003,\"Santos, Maria Clara D.\"\n2026-004,\"Lim, Bea\"");
        Assert.Equal([new("2026-003", "Santos", "Maria Clara", "D"), new ClassListRow("2026-004", "Lim", "Bea", null)], result.Rows);
    }

    [Fact]
    public void Reports_incomplete_lines()
    {
        var result = ClassListCsv.Parse("Student Number,Last Name,First Name\n2026-005,,Kim\n2026-006,Go,Ed");
        Assert.Single(result.Rows);
        Assert.Contains("Line 2", Assert.Single(result.Problems));
    }
}
