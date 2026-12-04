using HasaLab.Core.Entities;
using HasaLab.Core.Enums;
using HasaLab.Data.Import;
using Microsoft.EntityFrameworkCore;

namespace HasaLab.Data.Tests;

public class SeedAndImportTests(DatabaseFixture fixture)
{
    [Fact]
    public async Task Migration_seeds_languages_difficulties_and_default_rubrics()
    {
        fixture.RequireDatabase();
        await using var db = fixture.NewContext();

        var languages = await db.Languages.OrderBy(l => l.LanguageId).ToListAsync();
        Assert.Equal(["C", "C++", "C#", "Java", "Python", "PHP", "JavaScript"], languages.Select(l => l.Name));
        Assert.Equal(2.0m, languages.Single(l => l.LanguageId == LanguageId.Java).TimeMultiplier);

        var levels = await db.Difficulties.OrderBy(d => d.DifficultyId).ToListAsync();
        Assert.Equal(8, levels.Count);
        Assert.Equal(("Super Easy", "#22C55E"), (levels[0].Name, levels[0].ColorHex));
        Assert.Equal(("Super Hard", 60m), (levels[7].Name, levels[7].DefaultPoints));

        var rubrics = await db.Rubrics.Include(r => r.Criteria).OrderBy(r => r.RubricId).ToListAsync();
        Assert.Equal(4, rubrics.Count);
        Assert.All(rubrics, r => Assert.Equal(30, r.Criteria.Sum(c => c.MaxPoints)));
        Assert.Contains(rubrics.Single(r => r.Module == 2).Criteria, c => c.Name == "Object-oriented design");
    }

    [Fact]
    public async Task Imports_the_whole_problem_bank_with_hidden_parts()
    {
        fixture.RequireDatabase();
        await using var db = fixture.NewContext();

        Assert.Empty(fixture.FirstImport!.Warnings);
        Assert.Equal(fixture.Bank!.Problems.Count, await db.Problems.CountAsync(p => p.IsPublished && p.ExternalKey != null));
        Assert.Equal(fixture.Bank.Curriculum.Topics.Count, await db.Topics.CountAsync());

        var linq = await db.Topics.SingleAsync(t => t.Code == "CS8");
        Assert.Equal(LanguageId.CSharp, linq.LanguageId);

        var casting = await db.Problems.Include(p => p.Languages).Include(p => p.TestCases)
            .SingleAsync(p => p.ExternalKey == "213-media-library-casting");
        Assert.All(casting.Languages, l => Assert.False(string.IsNullOrEmpty(l.HarnessCode)));
        Assert.All(casting.Languages, l => Assert.False(string.IsNullOrEmpty(l.ReferenceSolution)));
        Assert.Contains(casting.TestCases, t => t.IsSample);
        Assert.Contains(casting.TestCases, t => !t.IsSample);   // hidden tests stay on the teacher PC
    }

    [Fact]
    public async Task Importing_again_updates_in_place()
    {
        fixture.RequireDatabase();
        await using var db = fixture.NewContext();
        var before = await db.Problems.Select(p => new { p.ExternalKey, p.ProblemId }).ToDictionaryAsync(p => p.ExternalKey!, p => p.ProblemId);
        var testsBefore = await db.TestCases.CountAsync();

        var report = await ContentImporter.ImportAsync(db, fixture.Bank!);

        Assert.Equal((0, 0), (report.TopicsAdded, report.ProblemsAdded));
        Assert.Equal(before.Count, report.ProblemsUpdated);
        await using var check = fixture.NewContext();
        var after = await check.Problems.Where(p => p.ExternalKey != null).ToDictionaryAsync(p => p.ExternalKey!, p => p.ProblemId);
        Assert.Equal(before, after);
        Assert.Equal(testsBefore, await check.TestCases.CountAsync());
    }
}

public class ConstraintTests(DatabaseFixture fixture)
{
    [Fact]
    public async Task Usernames_are_unique()
    {
        fixture.RequireDatabase();
        await using var db = fixture.NewContext();
        db.Users.Add(new AppUser { Username = "dup-user", PasswordHash = "x", Role = UserRole.Student, CreatedAt = DateTime.UtcNow });
        db.Users.Add(new AppUser { Username = "dup-user", PasswordHash = "y", Role = UserRole.Student, CreatedAt = DateTime.UtcNow });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Unclaimed_class_list_records_may_share_a_null_user_but_not_a_student_number()
    {
        fixture.RequireDatabase();
        await using var db = fixture.NewContext();
        var room = await fixture.CreateClassroomAsync(db, "C1");

        db.Students.Add(new Student { SectionId = room.Section.SectionId, StudentNumber = "2026-0002", LastName = "Reyes", FirstName = "Ana" });
        db.Students.Add(new Student { SectionId = room.Section.SectionId, StudentNumber = "2026-0003", LastName = "Santos", FirstName = "Kim" });
        await db.SaveChangesAsync();   // three students with UserId = NULL is fine

        await using var db2 = fixture.NewContext();
        db2.Students.Add(new Student { SectionId = room.Section.SectionId, StudentNumber = "2026-0002", LastName = "Copy", FirstName = "Cat" });
        await Assert.ThrowsAsync<DbUpdateException>(() => db2.SaveChangesAsync());
    }

    [Fact]
    public async Task Score_weights_must_add_up_to_one()
    {
        fixture.RequireDatabase();
        await using var db = fixture.NewContext();
        var room = await fixture.CreateClassroomAsync(db, "W1");
        var link = await db.ActivityProblems.SingleAsync(ap => ap.ActivityId == room.Activity.ActivityId);
        Assert.Equal((0.70m, 0.30m), (link.CorrectnessWeight, link.QualityWeight));

        link.CorrectnessWeight = 0.80m;
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task A_problem_with_submissions_cannot_be_deleted_but_an_unused_one_takes_its_tests_with_it()
    {
        fixture.RequireDatabase();
        await using var db = fixture.NewContext();
        var room = await fixture.CreateClassroomAsync(db, "D1");
        db.Submissions.Add(new Submission
        {
            SessionStudentId = room.Seat.SessionStudentId, ProblemId = room.Problem.ProblemId, LanguageId = LanguageId.Java,
            SourceCode = "class Main {}", SubmittedAt = DateTime.UtcNow, Verdict = Verdict.WrongAnswer,
        });
        await db.SaveChangesAsync();

        await using (var deleting = fixture.NewContext())
        {
            deleting.Problems.Remove(await deleting.Problems.SingleAsync(p => p.ProblemId == room.Problem.ProblemId));
            await Assert.ThrowsAsync<DbUpdateException>(() => deleting.SaveChangesAsync());
        }

        await using var scratch = fixture.NewContext();
        var topic = await scratch.Topics.FirstAsync();
        var unused = new Problem
        {
            Title = "Scratch", StatementMarkdown = "x", Topic = topic, DifficultyId = DifficultyLevel.Easy, TimeLimitMs = 1000,
            CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow,
            Languages = [new ProblemLanguage { LanguageId = LanguageId.Python, StarterCode = "" }],
            TestCases = [new TestCase { Input = "1", ExpectedOutput = "1", IsSample = true, SortOrder = 1 }],
        };
        scratch.Problems.Add(unused);
        await scratch.SaveChangesAsync();
        scratch.Problems.Remove(unused);
        await scratch.SaveChangesAsync();
        Assert.False(await scratch.TestCases.AnyAsync(t => t.ProblemId == unused.ProblemId));
        Assert.False(await scratch.ProblemLanguages.AnyAsync(l => l.ProblemId == unused.ProblemId));
    }
}

public class ViewTests(DatabaseFixture fixture)
{
    [Fact]
    public async Task Gradebook_and_problem_stats_summarize_submissions()
    {
        fixture.RequireDatabase();
        await using var db = fixture.NewContext();
        var room = await fixture.CreateClassroomAsync(db, "V1");
        var start = DateTime.UtcNow;
        Submission Make(Verdict verdict, decimal score, int minutes) => new()
        {
            SessionStudentId = room.Seat.SessionStudentId, ProblemId = room.Problem.ProblemId, LanguageId = LanguageId.Python,
            SourceCode = "print(1)", SubmittedAt = start.AddMinutes(minutes), Verdict = verdict, Score = score,
        };
        db.Submissions.AddRange(Make(Verdict.WrongAnswer, 40, 1), Make(Verdict.Accepted, 100, 5), Make(Verdict.Accepted, 100, 9));
        await db.SaveChangesAsync();

        var row = await db.SessionGradebook.SingleAsync(r => r.LabSessionId == room.Session.LabSessionId);
        Assert.Equal("Dela Cruz, Juan", row.StudentName);
        Assert.Equal(100m, row.BestScore);
        Assert.Equal(3, row.Attempts);
        Assert.Equal(start.AddMinutes(5), row.FirstAcceptedAt!.Value, TimeSpan.FromMilliseconds(5));

        var stats = await db.ProblemStats.SingleAsync(s => s.ProblemId == room.Problem.ProblemId);
        Assert.True(stats.StudentsAttempted >= 1);
        Assert.True(stats.StudentsSolved >= 1);

        var calibration = await db.DifficultyCalibration.OrderBy(c => c.DifficultyId).ToListAsync();
        Assert.Equal(8, calibration.Count);
        Assert.Equal(await db.Problems.CountAsync(), calibration.Sum(c => c.Problems));
    }
}

public class EntityRuleTests
{
    [Fact]
    public void Allowed_languages_mask()
    {
        var any = new ActivityProblem();
        Assert.True(any.AllowsLanguage(LanguageId.Php));

        var javaOnly = new ActivityProblem { AllowedLanguagesMask = ActivityProblem.MaskOf(LanguageId.Java) };
        Assert.True(javaOnly.AllowsLanguage(LanguageId.Java));
        Assert.False(javaOnly.AllowsLanguage(LanguageId.CSharp));

        var mask = ActivityProblem.MaskOf(LanguageId.C, LanguageId.JavaScript);
        Assert.Equal(0b0100_0001, mask);
    }
}
