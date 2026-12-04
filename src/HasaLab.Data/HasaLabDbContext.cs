using HasaLab.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace HasaLab.Data;

/// <summary>
/// HasaLabDb (§14) on the teacher PC's SQL Server Express. Tables use the singular names of §14.2 so the SQL views
/// (§14.3) and hand-written reports read naturally. Deletes are restricted unless a row is owned by its parent
/// (e.g. a problem's test cases), so grading history can't vanish by accident.
/// </summary>
public class HasaLabDbContext(DbContextOptions<HasaLabDbContext> options) : DbContext(options)
{
    public const string DefaultConnectionString =
        @"Server=.\SQLEXPRESS;Database=HasaLabDb;Trusted_Connection=True;TrustServerCertificate=True";

    // Accounts
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<Teacher> Teachers => Set<Teacher>();
    public DbSet<TeacherInvite> TeacherInvites => Set<TeacherInvite>();
    public DbSet<Section> Sections => Set<Section>();
    public DbSet<Student> Students => Set<Student>();

    // Problem bank
    public DbSet<Language> Languages => Set<Language>();
    public DbSet<Topic> Topics => Set<Topic>();
    public DbSet<Difficulty> Difficulties => Set<Difficulty>();
    public DbSet<Problem> Problems => Set<Problem>();
    public DbSet<ProblemLanguage> ProblemLanguages => Set<ProblemLanguage>();
    public DbSet<Blank> Blanks => Set<Blank>();
    public DbSet<TestCase> TestCases => Set<TestCase>();

    // Activities and sessions
    public DbSet<Activity> Activities => Set<Activity>();
    public DbSet<ActivityProblem> ActivityProblems => Set<ActivityProblem>();
    public DbSet<LabSession> LabSessions => Set<LabSession>();
    public DbSet<SessionStudent> SessionStudents => Set<SessionStudent>();
    public DbSet<Submission> Submissions => Set<Submission>();
    public DbSet<SubmissionResult> SubmissionResults => Set<SubmissionResult>();
    public DbSet<CodeSnapshot> CodeSnapshots => Set<CodeSnapshot>();
    public DbSet<Violation> Violations => Set<Violation>();

    // HASA Mentor and Return Work
    public DbSet<Rubric> Rubrics => Set<Rubric>();
    public DbSet<RubricCriterion> RubricCriteria => Set<RubricCriterion>();
    public DbSet<AiEvaluation> AiEvaluations => Set<AiEvaluation>();
    public DbSet<AiCriterionScore> AiCriterionScores => Set<AiCriterionScore>();
    public DbSet<AiLineComment> AiLineComments => Set<AiLineComment>();
    public DbSet<SubmissionReview> SubmissionReviews => Set<SubmissionReview>();
    public DbSet<ClarificationRequest> ClarificationRequests => Set<ClarificationRequest>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();

    // Read-only views (§14.3)
    public DbSet<SessionGradebookRow> SessionGradebook => Set<SessionGradebookRow>();
    public DbSet<ProblemStatsRow> ProblemStats => Set<ProblemStatsRow>();
    public DbSet<DifficultyCalibrationRow> DifficultyCalibration => Set<DifficultyCalibrationRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(HasaLabDbContext).Assembly);

        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            if (entity.GetViewName() is not null) continue;
            entity.SetTableName(entity.ClrType.Name);   // §14.2 names: Teacher, Problem, …
            foreach (var foreignKey in entity.GetForeignKeys().Where(f => !f.IsOwnership && f.DeleteBehavior == DeleteBehavior.Cascade))
                foreignKey.DeleteBehavior = Configurations.Cascades.IsOwned(foreignKey) ? DeleteBehavior.Cascade : DeleteBehavior.Restrict;
        }
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Short text columns set their length in Configurations; any other string is nvarchar(max) (§14.2).
        configurationBuilder.Properties<decimal>().HavePrecision(6, 2);
    }
}
