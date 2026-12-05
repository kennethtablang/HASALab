using HasaLab.Core.Enums;
using HasaLab.Hub.Accounts;
using HasaLab.Hub.Sessions;
using HasaLab.Hub.Teaching;
using Microsoft.EntityFrameworkCore;

namespace HasaLab.Hub.Tests;

/// <summary>The difficulty levels are lab-wide, so the test that changes them doesn't run beside other changes to them.</summary>
[CollectionDefinition(Name)]
public sealed class DifficultyCollection
{
    public const string Name = "Difficulty levels";
}

/// <summary>Lab settings in HASA Console: Teacher Invite Codes (FR-T-27) and difficulty levels (FR-T-03a).</summary>
[Collection(DifficultyCollection.Name)]
public class LabSettingsTests(HubFixture hub)
{
    [Fact]
    public async Task Teachers_see_their_invites_and_can_withdraw_unused_ones()
    {
        hub.RequireHub();
        var (teacher, _) = await hub.CreateTeacherAsync("LS1");
        var (other, _) = await hub.CreateTeacherAsync("LS1b");
        var used = await hub.WithAccountsAsync((a, _) => a.CreateTeacherInviteAsync(teacher.TeacherId, TimeSpan.FromDays(1)));
        var waiting = await hub.WithAccountsAsync((a, _) => a.CreateTeacherInviteAsync(teacher.TeacherId, TimeSpan.FromDays(30)));
        await hub.WithAccountsAsync((a, _) => a.RegisterTeacherAsync(used, "co-ls1", "Ms. Santos", "Teach2026"));

        var invites = await hub.WithAccountsAsync((a, _) => a.TeacherInvitesAsync(teacher.TeacherId));
        Assert.Equal([waiting, used], invites.Select(i => i.Code));   // the one lasting longest first
        Assert.Equal("Ms. Santos (co-ls1)", invites[1].UsedBy);
        Assert.Null(invites[0].UsedBy);
        Assert.Empty(await hub.WithAccountsAsync((a, _) => a.TeacherInvitesAsync(other.TeacherId)));   // only your own
        Assert.Contains(await hub.WithAccountsAsync((a, _) => a.TeachersAsync()), t => t.Username == "co-ls1" && t.FullName == "Ms. Santos");

        // Used invites stay; another teacher can't withdraw yours; a withdrawn one can't be used.
        await Assert.ThrowsAsync<AccountException>(() => hub.WithAccountsAsync(async (a, _) => { await a.RevokeTeacherInviteAsync(teacher.TeacherId, used); return 0; }));
        await Assert.ThrowsAsync<AccountException>(() => hub.WithAccountsAsync(async (a, _) => { await a.RevokeTeacherInviteAsync(other.TeacherId, waiting); return 0; }));
        await hub.WithAccountsAsync(async (a, _) => { await a.RevokeTeacherInviteAsync(teacher.TeacherId, waiting); return 0; });
        await Assert.ThrowsAsync<AccountException>(() => hub.WithAccountsAsync((a, _) => a.RegisterTeacherAsync(waiting, "co-ls1c", "Mr. Late", "Teach2026")));
        Assert.Equal([used], (await hub.WithAccountsAsync((a, _) => a.TeacherInvitesAsync(teacher.TeacherId))).Select(i => i.Code));

        // From 1 hour to 30 days.
        await Assert.ThrowsAsync<AccountException>(() => hub.WithAccountsAsync((a, _) => a.CreateTeacherInviteAsync(teacher.TeacherId, TimeSpan.FromDays(90))));
        await Assert.ThrowsAsync<AccountException>(() => hub.WithAccountsAsync((a, _) => a.CreateTeacherInviteAsync(teacher.TeacherId, TimeSpan.FromMinutes(5))));
    }

    [Fact]
    public async Task Difficulty_levels_can_be_renamed_and_their_defaults_changed()
    {
        hub.RequireHub();
        var original = await hub.WithServiceAsync<ProblemEditor, List<DifficultyOption>>(e => e.DifficultiesAsync());
        Assert.Equal(8, original.Count);
        try
        {
            async Task<string> Refused(Func<DifficultyOption, DifficultyOption> change, int index = 0)
            {
                var levels = original.ToList();
                levels[index] = change(levels[index]);
                var e = await Assert.ThrowsAsync<AccountException>(() => hub.WithServiceAsync<ProblemEditor, bool>(async x => { await x.SaveDifficultiesAsync(levels); return true; }));
                return e.Message;
            }
            Assert.Contains("1 to 30 characters", await Refused(l => l with { Name = "  " }));
            Assert.Contains("#22C55E", await Refused(l => l with { ColorHex = "green" }));
            Assert.Contains("0 to 999.99", await Refused(l => l with { DefaultPoints = 1000 }));
            Assert.Contains("100 to 20000", await Refused(l => l with { DefaultTimeLimitMs = 50 }));
            Assert.Contains("Two levels", await Refused(l => l with { Name = original[0].Name }, index: 1));
            await Assert.ThrowsAsync<AccountException>(() => hub.WithServiceAsync<ProblemEditor, bool>(async x => { await x.SaveDifficultiesAsync(original.Take(7).ToList()); return true; }));

            var changed = original.ToList();
            changed[0] = changed[0] with { Name = "Warm-up", ColorHex = "#0ea5e9", DefaultPoints = 7.5m, DefaultTimeLimitMs = 1500 };
            await hub.WithServiceAsync<ProblemEditor, bool>(async x => { await x.SaveDifficultiesAsync(changed); return true; });

            var saved = (await hub.WithServiceAsync<ProblemEditor, List<DifficultyOption>>(e => e.DifficultiesAsync()))[0];
            Assert.Equal(("Warm-up", "#0EA5E9", 7.5m, 1500), (saved.Name, saved.ColorHex, saved.DefaultPoints, saved.DefaultTimeLimitMs));
            var hello = (await hub.WithServiceAsync<ProblemCatalog, List<ProblemSummary>>(c => c.ListAsync())).First(p => p.Difficulty == DifficultyLevel.SuperEasy);
            Assert.Equal(("Warm-up", "#0EA5E9", 7.5m), (hello.DifficultyName, hello.DifficultyColor, hello.DefaultPoints));

            // Students in a session see the lab's name and colour.
            var (teacher, _) = await hub.CreateTeacherAsync("LS2");
            var activity = await hub.WithServiceAsync<ActivityService, int>(a => a.SaveAsync(teacher.TeacherId,
                new ActivityDraft(null, "Levels", 30, false, false, ShieldTrigger.OnAccepted, [new ActivityProblemDraft(hello.ProblemId, 5, [])])));
            var problem = Assert.Single(await hub.WithServiceAsync<SessionService, IReadOnlyList<HasaLab.Protocol.StudentProblem>>(s => s.LoadProblemsAsync(activity)));
            Assert.Equal(("Warm-up", "#0EA5E9"), (problem.DifficultyName, problem.DifficultyColor));
        }
        finally
        {
            await hub.WithServiceAsync<ProblemEditor, bool>(async x => { await x.SaveDifficultiesAsync(original); return true; });
        }
    }
}
