using HasaLab.Core.Enums;

namespace HasaLab.Core.Entities;

// Accounts, teachers, sections and students (§3, §14.2, §14.2.1). Plain POCOs; the mapping lives in HasaLab.Data.

/// <summary>A sign-in account (§14.2.1). Teachers and students both sign in through an AppUser.</summary>
public class AppUser
{
    public int UserId { get; set; }
    public string Username { get; set; } = "";
    public string? Email { get; set; }

    /// <summary><c>PasswordHasher&lt;T&gt;</c> format (PBKDF2, salt embedded). Never a plain-text password.</summary>
    public string PasswordHash { get; set; } = "";

    public UserRole Role { get; set; }
    public AccountStatus Status { get; set; }
    public bool MustChangePassword { get; set; }
    public int FailedLoginCount { get; set; }
    public DateTime? LockoutEndAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }

    public Teacher? Teacher { get; set; }
    public Student? Student { get; set; }
}

public class Teacher
{
    public int TeacherId { get; set; }
    public int UserId { get; set; }
    public string FullName { get; set; } = "";
    public DateTime CreatedAt { get; set; }

    public AppUser User { get; set; } = null!;
    public List<Section> Sections { get; set; } = [];
}

/// <summary>Single-use code an existing teacher gives a new teacher (§3.2).</summary>
public class TeacherInvite
{
    public string InviteCode { get; set; } = "";
    public int CreatedBy { get; set; }
    public DateTime ExpiresAt { get; set; }
    public int? UsedByUserId { get; set; }

    public Teacher Creator { get; set; } = null!;
    public AppUser? UsedBy { get; set; }
}

/// <summary>A class section, e.g. BSIT-2A, with the enrollment code students register with (§3.2).</summary>
public class Section
{
    public int SectionId { get; set; }
    public int TeacherId { get; set; }
    public string Code { get; set; } = "";
    public string CourseCode { get; set; } = "";
    public string SchoolYear { get; set; } = "";
    public byte Term { get; set; }
    public string EnrollmentCode { get; set; } = "";
    public bool EnrollmentOpen { get; set; }

    public Teacher Teacher { get; set; } = null!;
    public List<Student> Students { get; set; } = [];
}

/// <summary>
/// A class-list record. <see cref="UserId"/> stays null until the student registers and claims the record
/// with a matching Student Number (§3.2).
/// </summary>
public class Student
{
    public int StudentId { get; set; }
    public int SectionId { get; set; }
    public int? UserId { get; set; }
    public string StudentNumber { get; set; } = "";
    public string LastName { get; set; } = "";
    public string FirstName { get; set; } = "";
    public string? MiddleInitial { get; set; }
    public bool IsActive { get; set; } = true;

    public Section Section { get; set; } = null!;
    public AppUser? User { get; set; }

    public string DisplayName => string.IsNullOrEmpty(MiddleInitial)
        ? $"{LastName}, {FirstName}"
        : $"{LastName}, {FirstName} {MiddleInitial}.";
}
