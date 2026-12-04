using HasaLab.Core.Content;
using HasaLab.Core.Entities;
using HasaLab.Core.Enums;
using HasaLab.Data;
using HasaLab.Data.Import;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

[assembly: AssemblyFixture(typeof(HasaLab.Data.Tests.DatabaseFixture))]

namespace HasaLab.Data.Tests;

/// <summary>
/// One throwaway database per test run on SQL Server LocalDB (or <c>HASA_TEST_DB</c>), migrated and loaded with the
/// real problem bank, then dropped. Tests are skipped, not failed, on machines without LocalDB.
/// </summary>
public sealed class DatabaseFixture : IAsyncLifetime
{
    public string ConnectionString { get; } =
        Environment.GetEnvironmentVariable("HASA_TEST_DB") is { Length: > 0 } custom
            ? custom
            : $@"Server=(localdb)\MSSQLLocalDB;Database=HasaLabTest_{Guid.NewGuid():N};Trusted_Connection=True;TrustServerCertificate=True";

    public bool IsAvailable { get; private set; }
    public string? UnavailableReason { get; private set; }
    public ImportReport? FirstImport { get; private set; }
    public ProblemBank? Bank { get; private set; }

    public HasaLabDbContext NewContext() => HasaLabDatabase.CreateContext(ConnectionString);

    public void RequireDatabase() => Assert.SkipUnless(IsAvailable, $"No test database: {UnavailableReason}");

    public async ValueTask InitializeAsync()
    {
        try
        {
            await using var db = NewContext();
            await HasaLabDatabase.MigrateAsync(db);
            var root = ProblemBank.FindRoot() ?? throw new DirectoryNotFoundException("content/ not found.");
            Bank = ProblemBank.Load(root);
            FirstImport = await ContentImporter.ImportAsync(db, Bank);
            IsAvailable = true;
        }
        catch (SqlException e)
        {
            UnavailableReason = e.Message;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (!IsAvailable) return;
        await using var db = NewContext();
        await db.Database.EnsureDeletedAsync();
    }

    /// <summary>A teacher with one section, one student and one activity on the first problem, ready for a session.</summary>
    public async Task<Classroom> CreateClassroomAsync(HasaLabDbContext db, string tag)
    {
        var now = DateTime.UtcNow;
        var teacher = new Teacher
        {
            FullName = "Ms. Tester " + tag,
            CreatedAt = now,
            User = new AppUser { Username = "t-" + tag, PasswordHash = "x", Role = UserRole.Teacher, Status = AccountStatus.Active, CreatedAt = now },
        };
        var section = new Section
        {
            Teacher = teacher, Code = "BSIT-" + tag, CourseCode = "IT1908", SchoolYear = "2026-2027", Term = 1,
            EnrollmentCode = tag.PadRight(8, 'X')[..8], EnrollmentOpen = true,
        };
        var student = new Student { Section = section, StudentNumber = "2026-" + tag, LastName = "Dela Cruz", FirstName = "Juan" };
        var problem = await db.Problems.OrderBy(p => p.ProblemId).FirstAsync();
        var activity = new Activity { Teacher = teacher, Title = "Lab " + tag, CreatedAt = now };
        activity.Problems.Add(new ActivityProblem { Problem = problem, Points = 10, SortOrder = 1 });
        var session = new LabSession { Activity = activity, Section = section, SessionPin = tag.PadRight(6, '0')[..6], Status = LabSessionStatus.Live, StartedAt = now };
        var seat = new SessionStudent { LabSession = session, Student = student, JoinedAt = now, MachineName = "CL2-PC14" };
        db.AddRange(teacher, section, student, activity, session, seat);
        await db.SaveChangesAsync();
        return new Classroom(teacher, section, student, problem, activity, session, seat);
    }
}

public sealed record Classroom(
    Teacher Teacher, Section Section, Student Student, Problem Problem, Activity Activity, LabSession Session, SessionStudent Seat);
