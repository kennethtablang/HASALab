using HasaLab.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HasaLab.Data.Configurations;

/// <summary>
/// The only relationships that delete their children with the parent: rows that are part of their parent
/// (a problem's tests, an evaluation's scores). Everything else is Restrict, so e.g. a problem with submissions
/// can't be deleted (unpublish it instead) and SQL Server never sees multiple cascade paths.
/// </summary>
internal static class Cascades
{
    private static readonly HashSet<(Type Dependent, Type Principal)> Owned =
    [
        (typeof(ProblemLanguage), typeof(Problem)),
        (typeof(Blank), typeof(ProblemLanguage)),
        (typeof(TestCase), typeof(Problem)),
        (typeof(ActivityProblem), typeof(Activity)),
        (typeof(SubmissionResult), typeof(Submission)),
        (typeof(RubricCriterion), typeof(Rubric)),
        (typeof(AiCriterionScore), typeof(AiEvaluation)),
        (typeof(AiLineComment), typeof(AiEvaluation)),
    ];

    public static bool IsOwned(IMutableForeignKey key) =>
        Owned.Contains((key.DeclaringEntityType.ClrType, key.PrincipalEntityType.ClrType));
}

// ── Accounts (§14.2.1) ───────────────────────────────────────────────────────────────────────────────

internal sealed class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> b)
    {
        b.HasKey(u => u.UserId);
        b.Property(u => u.Username).HasMaxLength(50);
        b.HasIndex(u => u.Username).IsUnique();
        b.Property(u => u.Email).HasMaxLength(150);
        b.HasIndex(u => u.Email).IsUnique();   // SQL Server filters out NULLs: unique only when present
        b.Property(u => u.PasswordHash).HasMaxLength(200);
    }
}

internal sealed class TeacherConfiguration : IEntityTypeConfiguration<Teacher>
{
    public void Configure(EntityTypeBuilder<Teacher> b)
    {
        b.HasKey(t => t.TeacherId);
        b.Property(t => t.FullName).HasMaxLength(100);
        b.HasOne(t => t.User).WithOne(u => u.Teacher).HasForeignKey<Teacher>(t => t.UserId);
    }
}

internal sealed class TeacherInviteConfiguration : IEntityTypeConfiguration<TeacherInvite>
{
    public void Configure(EntityTypeBuilder<TeacherInvite> b)
    {
        b.HasKey(i => i.InviteCode);
        b.Property(i => i.InviteCode).HasMaxLength(10).IsFixedLength().IsUnicode(false);
        b.HasOne(i => i.Creator).WithMany().HasForeignKey(i => i.CreatedBy);
        b.HasOne(i => i.UsedBy).WithMany().HasForeignKey(i => i.UsedByUserId);
    }
}

internal sealed class SectionConfiguration : IEntityTypeConfiguration<Section>
{
    public void Configure(EntityTypeBuilder<Section> b)
    {
        b.HasKey(s => s.SectionId);
        b.Property(s => s.Code).HasMaxLength(30);
        b.Property(s => s.CourseCode).HasMaxLength(20);
        b.Property(s => s.SchoolYear).HasMaxLength(9);
        b.Property(s => s.EnrollmentCode).HasMaxLength(8).IsFixedLength().IsUnicode(false);
        b.HasIndex(s => s.EnrollmentCode).IsUnique();
        b.HasOne(s => s.Teacher).WithMany(t => t.Sections).HasForeignKey(s => s.TeacherId);
    }
}

internal sealed class StudentConfiguration : IEntityTypeConfiguration<Student>
{
    public void Configure(EntityTypeBuilder<Student> b)
    {
        b.HasKey(s => s.StudentId);
        b.Property(s => s.StudentNumber).HasMaxLength(20);
        b.HasIndex(s => new { s.SectionId, s.StudentNumber }).IsUnique();
        b.Property(s => s.LastName).HasMaxLength(50);
        b.Property(s => s.FirstName).HasMaxLength(50);
        b.Property(s => s.MiddleInitial).HasMaxLength(3);
        b.HasOne(s => s.Section).WithMany(c => c.Students).HasForeignKey(s => s.SectionId);
        b.HasOne(s => s.User).WithOne(u => u.Student).HasForeignKey<Student>(s => s.UserId);   // unique when not null
    }
}

// ── Problem bank (§14.2) ─────────────────────────────────────────────────────────────────────────────

internal sealed class LanguageConfiguration : IEntityTypeConfiguration<Language>
{
    public void Configure(EntityTypeBuilder<Language> b)
    {
        b.HasKey(l => l.LanguageId);
        b.Property(l => l.LanguageId).ValueGeneratedNever();
        b.Property(l => l.Name).HasMaxLength(20);
        b.Property(l => l.FileName).HasMaxLength(30);
        b.Property(l => l.CompileCommand).HasMaxLength(300);
        b.Property(l => l.RunCommand).HasMaxLength(300);
        b.Property(l => l.TimeMultiplier).HasPrecision(3, 1);
        b.Property(l => l.SyntaxDefinition).HasMaxLength(50);
        b.HasData(Seed.LookupSeed.Languages);
    }
}

internal sealed class TopicConfiguration : IEntityTypeConfiguration<Topic>
{
    public void Configure(EntityTypeBuilder<Topic> b)
    {
        b.HasKey(t => t.TopicId);
        b.Property(t => t.Code).HasMaxLength(10);
        b.HasIndex(t => t.Code).IsUnique();
        b.Property(t => t.Title).HasMaxLength(100);
        b.Property(t => t.Description).HasMaxLength(500);
        b.HasOne(t => t.Language).WithMany().HasForeignKey(t => t.LanguageId);
    }
}

internal sealed class DifficultyConfiguration : IEntityTypeConfiguration<Difficulty>
{
    public void Configure(EntityTypeBuilder<Difficulty> b)
    {
        b.HasKey(d => d.DifficultyId);
        b.Property(d => d.DifficultyId).ValueGeneratedNever();
        b.Property(d => d.Name).HasMaxLength(30);
        b.Property(d => d.ColorHex).HasMaxLength(7).IsFixedLength().IsUnicode(false);
        b.Property(d => d.DefaultPoints).HasPrecision(5, 2);
        b.Property(d => d.Description).HasMaxLength(300);
        b.HasData(Seed.LookupSeed.Difficulties);
    }
}

internal sealed class ProblemConfiguration : IEntityTypeConfiguration<Problem>
{
    public void Configure(EntityTypeBuilder<Problem> b)
    {
        b.HasKey(p => p.ProblemId);
        b.Property(p => p.ExternalKey).HasMaxLength(100);
        b.HasIndex(p => p.ExternalKey).IsUnique();
        b.Property(p => p.Title).HasMaxLength(150);
        b.HasIndex(p => new { p.TopicId, p.DifficultyId });
        b.HasOne(p => p.Topic).WithMany(t => t.Problems).HasForeignKey(p => p.TopicId);
        b.HasOne(p => p.Difficulty).WithMany().HasForeignKey(p => p.DifficultyId);
        b.HasOne(p => p.Author).WithMany().HasForeignKey(p => p.CreatedBy);
    }
}

internal sealed class ProblemLanguageConfiguration : IEntityTypeConfiguration<ProblemLanguage>
{
    public void Configure(EntityTypeBuilder<ProblemLanguage> b)
    {
        b.HasKey(pl => new { pl.ProblemId, pl.LanguageId });
        b.HasOne(pl => pl.Problem).WithMany(p => p.Languages).HasForeignKey(pl => pl.ProblemId);
        b.HasOne(pl => pl.Language).WithMany().HasForeignKey(pl => pl.LanguageId);
    }
}

internal sealed class BlankConfiguration : IEntityTypeConfiguration<Blank>
{
    public void Configure(EntityTypeBuilder<Blank> b)
    {
        b.HasKey(x => x.BlankId);
        b.Property(x => x.AcceptedPattern).HasMaxLength(500);
        b.HasIndex(x => new { x.ProblemId, x.LanguageId, x.BlankNo }).IsUnique();
        b.HasOne(x => x.ProblemLanguage).WithMany(pl => pl.Blanks).HasForeignKey(x => new { x.ProblemId, x.LanguageId });
    }
}

internal sealed class TestCaseConfiguration : IEntityTypeConfiguration<TestCase>
{
    public void Configure(EntityTypeBuilder<TestCase> b)
    {
        b.HasKey(t => t.TestCaseId);
        b.Property(t => t.Name).HasMaxLength(100);
        b.HasIndex(t => new { t.ProblemId, t.SortOrder });
        b.HasOne(t => t.Problem).WithMany(p => p.TestCases).HasForeignKey(t => t.ProblemId);
    }
}

// ── Activities and sessions (§14.2) ──────────────────────────────────────────────────────────────────

internal sealed class ActivityConfiguration : IEntityTypeConfiguration<Activity>
{
    public void Configure(EntityTypeBuilder<Activity> b)
    {
        b.HasKey(a => a.ActivityId);
        b.Property(a => a.Title).HasMaxLength(150);
        b.HasOne(a => a.Teacher).WithMany().HasForeignKey(a => a.TeacherId);
    }
}

internal sealed class ActivityProblemConfiguration : IEntityTypeConfiguration<ActivityProblem>
{
    public void Configure(EntityTypeBuilder<ActivityProblem> b)
    {
        b.HasKey(ap => new { ap.ActivityId, ap.ProblemId });
        b.Property(ap => ap.Points).HasPrecision(5, 2);
        b.Property(ap => ap.CorrectnessWeight).HasPrecision(4, 2).HasDefaultValue(0.70m);
        b.Property(ap => ap.QualityWeight).HasPrecision(4, 2).HasDefaultValue(0.30m);
        b.ToTable(t => t.HasCheckConstraint("CK_ActivityProblem_Weights", "[CorrectnessWeight] + [QualityWeight] = 1"));
        b.HasOne(ap => ap.Activity).WithMany(a => a.Problems).HasForeignKey(ap => ap.ActivityId);
        b.HasOne(ap => ap.Problem).WithMany().HasForeignKey(ap => ap.ProblemId);
        b.HasOne(ap => ap.Rubric).WithMany().HasForeignKey(ap => ap.RubricId);
    }
}

internal sealed class LabSessionConfiguration : IEntityTypeConfiguration<LabSession>
{
    public void Configure(EntityTypeBuilder<LabSession> b)
    {
        b.HasKey(s => s.LabSessionId);
        b.Property(s => s.SessionPin).HasMaxLength(6).IsFixedLength().IsUnicode(false);
        b.HasIndex(s => new { s.SessionPin, s.Status });
        b.HasOne(s => s.Activity).WithMany().HasForeignKey(s => s.ActivityId);
        b.HasOne(s => s.Section).WithMany().HasForeignKey(s => s.SectionId);
    }
}

internal sealed class SessionStudentConfiguration : IEntityTypeConfiguration<SessionStudent>
{
    public void Configure(EntityTypeBuilder<SessionStudent> b)
    {
        b.HasKey(s => s.SessionStudentId);
        b.HasIndex(s => new { s.LabSessionId, s.StudentId }).IsUnique();
        b.Property(s => s.MachineName).HasMaxLength(50);
        b.Property(s => s.IpAddress).HasMaxLength(45).IsUnicode(false);
        b.HasOne(s => s.LabSession).WithMany(l => l.Students).HasForeignKey(s => s.LabSessionId);
        b.HasOne(s => s.Student).WithMany().HasForeignKey(s => s.StudentId);
    }
}

internal sealed class SubmissionConfiguration : IEntityTypeConfiguration<Submission>
{
    public void Configure(EntityTypeBuilder<Submission> b)
    {
        b.HasKey(s => s.SubmissionId);
        b.Property(s => s.Score).HasPrecision(5, 2);
        b.HasIndex(s => new { s.SessionStudentId, s.ProblemId });
        b.HasIndex(s => s.ProblemId);
        b.HasOne(s => s.SessionStudent).WithMany(ss => ss.Submissions).HasForeignKey(s => s.SessionStudentId);
        b.HasOne(s => s.Problem).WithMany().HasForeignKey(s => s.ProblemId);
        b.HasOne(s => s.Language).WithMany().HasForeignKey(s => s.LanguageId);
    }
}

internal sealed class SubmissionResultConfiguration : IEntityTypeConfiguration<SubmissionResult>
{
    public void Configure(EntityTypeBuilder<SubmissionResult> b)
    {
        b.HasKey(r => new { r.SubmissionId, r.TestCaseId });
        b.Property(r => r.ActualOutput).HasMaxLength(4000);
        b.HasOne(r => r.Submission).WithMany(s => s.Results).HasForeignKey(r => r.SubmissionId);
        b.HasOne(r => r.TestCase).WithMany().HasForeignKey(r => r.TestCaseId);
    }
}

internal sealed class CodeSnapshotConfiguration : IEntityTypeConfiguration<CodeSnapshot>
{
    public void Configure(EntityTypeBuilder<CodeSnapshot> b)
    {
        b.HasKey(s => s.CodeSnapshotId);
        b.HasIndex(s => new { s.SessionStudentId, s.ProblemId, s.CapturedAt });
        b.HasOne(s => s.SessionStudent).WithMany().HasForeignKey(s => s.SessionStudentId);
        b.HasOne<Problem>().WithMany().HasForeignKey(s => s.ProblemId);
        b.HasOne<Language>().WithMany().HasForeignKey(s => s.LanguageId);
    }
}

internal sealed class ViolationConfiguration : IEntityTypeConfiguration<Violation>
{
    public void Configure(EntityTypeBuilder<Violation> b)
    {
        b.HasKey(v => v.ViolationId);
        b.Property(v => v.Details).HasMaxLength(500);
        b.HasIndex(v => new { v.SessionStudentId, v.OccurredAt });
        b.HasOne(v => v.SessionStudent).WithMany().HasForeignKey(v => v.SessionStudentId);
    }
}

// ── HASA Mentor and Return Work (§14.2.2) ────────────────────────────────────────────────────────────

internal sealed class RubricConfiguration : IEntityTypeConfiguration<Rubric>
{
    public void Configure(EntityTypeBuilder<Rubric> b)
    {
        b.HasKey(r => r.RubricId);
        b.Property(r => r.Name).HasMaxLength(100);
        b.HasOne(r => r.Author).WithMany().HasForeignKey(r => r.CreatedBy);
        b.HasData(Seed.RubricSeed.Rubrics);
    }
}

internal sealed class RubricCriterionConfiguration : IEntityTypeConfiguration<RubricCriterion>
{
    public void Configure(EntityTypeBuilder<RubricCriterion> b)
    {
        b.HasKey(c => c.CriterionId);
        b.Property(c => c.Name).HasMaxLength(80);
        b.Property(c => c.Description).HasMaxLength(500);
        b.HasOne(c => c.Rubric).WithMany(r => r.Criteria).HasForeignKey(c => c.RubricId);
        b.HasData(Seed.RubricSeed.Criteria);
    }
}

internal sealed class AiEvaluationConfiguration : IEntityTypeConfiguration<AiEvaluation>
{
    public void Configure(EntityTypeBuilder<AiEvaluation> b)
    {
        b.HasKey(e => e.AiEvaluationId);
        b.Property(e => e.ModelId).HasMaxLength(100);
        b.Property(e => e.PromptVersion).HasMaxLength(20);
        b.HasIndex(e => e.Status);
        b.HasIndex(e => e.SubmissionId);
        b.HasOne(e => e.Submission).WithMany().HasForeignKey(e => e.SubmissionId);
        b.HasOne(e => e.Rubric).WithMany().HasForeignKey(e => e.RubricId);
    }
}

internal sealed class AiCriterionScoreConfiguration : IEntityTypeConfiguration<AiCriterionScore>
{
    public void Configure(EntityTypeBuilder<AiCriterionScore> b)
    {
        b.HasKey(s => new { s.AiEvaluationId, s.CriterionId });
        b.Property(s => s.Score).HasPrecision(5, 2);
        b.Property(s => s.Justification).HasMaxLength(1000);
        b.HasOne(s => s.Evaluation).WithMany(e => e.Scores).HasForeignKey(s => s.AiEvaluationId);
        b.HasOne(s => s.Criterion).WithMany().HasForeignKey(s => s.CriterionId);
    }
}

internal sealed class AiLineCommentConfiguration : IEntityTypeConfiguration<AiLineComment>
{
    public void Configure(EntityTypeBuilder<AiLineComment> b)
    {
        b.HasKey(c => c.AiLineCommentId);
        b.Property(c => c.Comment).HasMaxLength(500);
        b.HasOne(c => c.Evaluation).WithMany(e => e.LineComments).HasForeignKey(c => c.AiEvaluationId);
    }
}

internal sealed class SubmissionReviewConfiguration : IEntityTypeConfiguration<SubmissionReview>
{
    public void Configure(EntityTypeBuilder<SubmissionReview> b)
    {
        b.HasKey(r => r.SubmissionId);
        b.Property(r => r.SubmissionId).ValueGeneratedNever();
        b.Property(r => r.CorrectnessScore).HasPrecision(5, 2);
        b.Property(r => r.AiQualityScore).HasPrecision(5, 2);
        b.Property(r => r.FinalQualityScore).HasPrecision(5, 2);
        b.Property(r => r.FinalScore).HasPrecision(5, 2);
        b.Property(r => r.TeacherComment).HasMaxLength(2000);
        b.Property(r => r.MaxScore).HasPrecision(5, 2);
        b.Property(r => r.QualityMax).HasPrecision(5, 2);
        b.Property(r => r.CorrectnessWeight).HasPrecision(4, 2).HasDefaultValue(0.70m);
        b.Property(r => r.FinalSummary).HasMaxLength(2000);
        b.HasIndex(r => r.Status);
        b.HasOne(r => r.Evaluation).WithMany().HasForeignKey(r => r.AiEvaluationId);
        b.HasOne<Rubric>().WithMany().HasForeignKey(r => r.RubricId);
        b.HasOne(r => r.Submission).WithOne().HasForeignKey<SubmissionReview>(r => r.SubmissionId);
        b.HasOne(r => r.Reviewer).WithMany().HasForeignKey(r => r.ReviewedBy);
    }
}

internal sealed class ClarificationRequestConfiguration : IEntityTypeConfiguration<ClarificationRequest>
{
    public void Configure(EntityTypeBuilder<ClarificationRequest> b)
    {
        b.HasKey(c => c.ClarificationRequestId);
        b.Property(c => c.StudentMessage).HasMaxLength(1000);
        b.Property(c => c.TeacherReply).HasMaxLength(1000);
        b.HasOne(c => c.Submission).WithMany().HasForeignKey(c => c.SubmissionId);
    }
}

internal sealed class AppSettingConfiguration : IEntityTypeConfiguration<AppSetting>
{
    public void Configure(EntityTypeBuilder<AppSetting> b)
    {
        b.HasKey(s => s.Key);
        b.Property(s => s.Key).HasMaxLength(100);
    }
}

// ── Views (§14.3) ────────────────────────────────────────────────────────────────────────────────────

internal sealed class ViewConfigurations :
    IEntityTypeConfiguration<SessionGradebookRow>,
    IEntityTypeConfiguration<ProblemStatsRow>,
    IEntityTypeConfiguration<DifficultyCalibrationRow>
{
    public void Configure(EntityTypeBuilder<SessionGradebookRow> b)
    {
        b.HasNoKey().ToView("vw_SessionGradebook");
        b.Property(r => r.BestScore).HasPrecision(5, 2);
    }

    public void Configure(EntityTypeBuilder<ProblemStatsRow> b) => b.HasNoKey().ToView("vw_ProblemStats");

    public void Configure(EntityTypeBuilder<DifficultyCalibrationRow> b) => b.HasNoKey().ToView("vw_DifficultyCalibration");
}
