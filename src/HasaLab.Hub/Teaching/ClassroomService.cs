using HasaLab.Core.Enums;
using HasaLab.Data;
using HasaLab.Hub.Accounts;
using HasaLab.Protocol;
using Microsoft.EntityFrameworkCore;

namespace HasaLab.Hub.Teaching;

/// <summary>A section in HASA Console's list (FR-T-02, FR-T-25).</summary>
public sealed record SectionSummary(int SectionId, string Code, string CourseCode, string SchoolYear, byte Term,
    string EnrollmentCode, bool EnrollmentOpen, int StudentCount, int RegisteredCount, int PendingCount);

/// <summary>One class-list record and the account linked to it, if the student has registered.</summary>
public sealed record RosterRow(int StudentId, string StudentNumber, string Name, bool IsActive,
    int? UserId, string? Username, AccountStatus? Status, bool MustChangePassword, DateTime? LastLoginAt);

/// <summary>Teacher-side reads of sections and class lists. Changes go through <see cref="AccountService"/>.</summary>
public sealed class ClassroomService(HasaLabDbContext db)
{
    public Task<List<SectionSummary>> ListSectionsAsync(int teacherId, CancellationToken ct = default) =>
        db.Sections.Where(s => s.TeacherId == teacherId)
            .OrderByDescending(s => s.SchoolYear).ThenBy(s => s.Term).ThenBy(s => s.Code)
            .Select(s => new SectionSummary(s.SectionId, s.Code, s.CourseCode, s.SchoolYear, s.Term, s.EnrollmentCode, s.EnrollmentOpen,
                s.Students.Count(st => st.IsActive),
                s.Students.Count(st => st.IsActive && st.User != null && st.User.Status != AccountStatus.Pending),
                s.Students.Count(st => st.User != null && st.User.Status == AccountStatus.Pending)))
            .ToListAsync(ct);

    public async Task<List<RosterRow>> RosterAsync(int teacherId, int sectionId, CancellationToken ct = default)
    {
        if (!await db.Sections.AnyAsync(s => s.SectionId == sectionId && s.TeacherId == teacherId, ct))
            throw new AccountException(ErrorCodes.NotFound, "That section was not found.", 404);
        return await db.Students.Where(s => s.SectionId == sectionId)
            .OrderBy(s => s.LastName).ThenBy(s => s.FirstName).ThenBy(s => s.StudentNumber)
            .Select(s => new RosterRow(s.StudentId, s.StudentNumber,
                s.LastName + ", " + s.FirstName + (s.MiddleInitial != null && s.MiddleInitial != "" ? " " + s.MiddleInitial + "." : ""),
                s.IsActive, s.UserId, s.User != null ? s.User.Username : null, s.User != null ? s.User.Status : null,
                s.User != null && s.User.MustChangePassword, s.User != null ? s.User.LastLoginAt : null))
            .ToListAsync(ct);
    }
}
