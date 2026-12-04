using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace HasaLab.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AppSetting",
                columns: table => new
                {
                    Key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Value = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsSecret = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppSetting", x => x.Key);
                });

            migrationBuilder.CreateTable(
                name: "AppUser",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Username = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    PasswordHash = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Role = table.Column<byte>(type: "tinyint", nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    MustChangePassword = table.Column<bool>(type: "bit", nullable: false),
                    FailedLoginCount = table.Column<int>(type: "int", nullable: false),
                    LockoutEndAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastLoginAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppUser", x => x.UserId);
                });

            migrationBuilder.CreateTable(
                name: "Difficulty",
                columns: table => new
                {
                    DifficultyId = table.Column<byte>(type: "tinyint", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ColorHex = table.Column<string>(type: "char(7)", unicode: false, fixedLength: true, maxLength: 7, nullable: false),
                    DefaultPoints = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    DefaultTimeLimitMs = table.Column<int>(type: "int", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Difficulty", x => x.DifficultyId);
                });

            migrationBuilder.CreateTable(
                name: "Language",
                columns: table => new
                {
                    LanguageId = table.Column<byte>(type: "tinyint", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    CompileCommand = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    RunCommand = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    TimeMultiplier = table.Column<decimal>(type: "decimal(3,1)", precision: 3, scale: 1, nullable: false),
                    SyntaxDefinition = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Language", x => x.LanguageId);
                });

            migrationBuilder.CreateTable(
                name: "Teacher",
                columns: table => new
                {
                    TeacherId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    FullName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Teacher", x => x.TeacherId);
                    table.ForeignKey(
                        name: "FK_Teacher_AppUser_UserId",
                        column: x => x.UserId,
                        principalTable: "AppUser",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Topic",
                columns: table => new
                {
                    TopicId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Module = table.Column<byte>(type: "tinyint", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    LanguageId = table.Column<byte>(type: "tinyint", nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Topic", x => x.TopicId);
                    table.ForeignKey(
                        name: "FK_Topic_Language_LanguageId",
                        column: x => x.LanguageId,
                        principalTable: "Language",
                        principalColumn: "LanguageId");
                });

            migrationBuilder.CreateTable(
                name: "Activity",
                columns: table => new
                {
                    ActivityId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TeacherId = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    DurationMinutes = table.Column<int>(type: "int", nullable: true),
                    AllowExternalPaste = table.Column<bool>(type: "bit", nullable: false),
                    AllowAutoComplete = table.Column<bool>(type: "bit", nullable: false),
                    ShieldTrigger = table.Column<byte>(type: "tinyint", nullable: false),
                    IdleShieldSeconds = table.Column<int>(type: "int", nullable: true),
                    StrictLockdown = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Activity", x => x.ActivityId);
                    table.ForeignKey(
                        name: "FK_Activity_Teacher_TeacherId",
                        column: x => x.TeacherId,
                        principalTable: "Teacher",
                        principalColumn: "TeacherId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Rubric",
                columns: table => new
                {
                    RubricId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Module = table.Column<byte>(type: "tinyint", nullable: true),
                    IsDefault = table.Column<bool>(type: "bit", nullable: false),
                    CreatedBy = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Rubric", x => x.RubricId);
                    table.ForeignKey(
                        name: "FK_Rubric_Teacher_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Teacher",
                        principalColumn: "TeacherId");
                });

            migrationBuilder.CreateTable(
                name: "Section",
                columns: table => new
                {
                    SectionId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TeacherId = table.Column<int>(type: "int", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    CourseCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SchoolYear = table.Column<string>(type: "nvarchar(9)", maxLength: 9, nullable: false),
                    Term = table.Column<byte>(type: "tinyint", nullable: false),
                    EnrollmentCode = table.Column<string>(type: "char(8)", unicode: false, fixedLength: true, maxLength: 8, nullable: false),
                    EnrollmentOpen = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Section", x => x.SectionId);
                    table.ForeignKey(
                        name: "FK_Section_Teacher_TeacherId",
                        column: x => x.TeacherId,
                        principalTable: "Teacher",
                        principalColumn: "TeacherId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TeacherInvite",
                columns: table => new
                {
                    InviteCode = table.Column<string>(type: "char(10)", unicode: false, fixedLength: true, maxLength: 10, nullable: false),
                    CreatedBy = table.Column<int>(type: "int", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UsedByUserId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TeacherInvite", x => x.InviteCode);
                    table.ForeignKey(
                        name: "FK_TeacherInvite_AppUser_UsedByUserId",
                        column: x => x.UsedByUserId,
                        principalTable: "AppUser",
                        principalColumn: "UserId");
                    table.ForeignKey(
                        name: "FK_TeacherInvite_Teacher_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Teacher",
                        principalColumn: "TeacherId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Problem",
                columns: table => new
                {
                    ProblemId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ExternalKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    TopicId = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    StatementMarkdown = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ProblemType = table.Column<byte>(type: "tinyint", nullable: false),
                    DifficultyId = table.Column<byte>(type: "tinyint", nullable: false),
                    BloomLevel = table.Column<byte>(type: "tinyint", nullable: false),
                    TimeLimitMs = table.Column<int>(type: "int", nullable: false),
                    MemoryLimitMb = table.Column<int>(type: "int", nullable: false),
                    IsPublished = table.Column<bool>(type: "bit", nullable: false),
                    CreatedBy = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Problem", x => x.ProblemId);
                    table.ForeignKey(
                        name: "FK_Problem_Difficulty_DifficultyId",
                        column: x => x.DifficultyId,
                        principalTable: "Difficulty",
                        principalColumn: "DifficultyId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Problem_Teacher_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Teacher",
                        principalColumn: "TeacherId");
                    table.ForeignKey(
                        name: "FK_Problem_Topic_TopicId",
                        column: x => x.TopicId,
                        principalTable: "Topic",
                        principalColumn: "TopicId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RubricCriterion",
                columns: table => new
                {
                    CriterionId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RubricId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    MaxPoints = table.Column<int>(type: "int", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RubricCriterion", x => x.CriterionId);
                    table.ForeignKey(
                        name: "FK_RubricCriterion_Rubric_RubricId",
                        column: x => x.RubricId,
                        principalTable: "Rubric",
                        principalColumn: "RubricId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LabSession",
                columns: table => new
                {
                    LabSessionId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ActivityId = table.Column<int>(type: "int", nullable: false),
                    SectionId = table.Column<int>(type: "int", nullable: false),
                    SessionPin = table.Column<string>(type: "char(6)", unicode: false, fixedLength: true, maxLength: 6, nullable: false),
                    StartedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EndedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Status = table.Column<byte>(type: "tinyint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LabSession", x => x.LabSessionId);
                    table.ForeignKey(
                        name: "FK_LabSession_Activity_ActivityId",
                        column: x => x.ActivityId,
                        principalTable: "Activity",
                        principalColumn: "ActivityId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LabSession_Section_SectionId",
                        column: x => x.SectionId,
                        principalTable: "Section",
                        principalColumn: "SectionId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Student",
                columns: table => new
                {
                    StudentId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SectionId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: true),
                    StudentNumber = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    LastName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    FirstName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    MiddleInitial = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Student", x => x.StudentId);
                    table.ForeignKey(
                        name: "FK_Student_AppUser_UserId",
                        column: x => x.UserId,
                        principalTable: "AppUser",
                        principalColumn: "UserId");
                    table.ForeignKey(
                        name: "FK_Student_Section_SectionId",
                        column: x => x.SectionId,
                        principalTable: "Section",
                        principalColumn: "SectionId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ActivityProblem",
                columns: table => new
                {
                    ActivityId = table.Column<int>(type: "int", nullable: false),
                    ProblemId = table.Column<int>(type: "int", nullable: false),
                    Points = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    AllowedLanguagesMask = table.Column<byte>(type: "tinyint", nullable: false),
                    RubricId = table.Column<int>(type: "int", nullable: true),
                    CorrectnessWeight = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: false, defaultValue: 0.70m),
                    QualityWeight = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: false, defaultValue: 0.30m)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ActivityProblem", x => new { x.ActivityId, x.ProblemId });
                    table.CheckConstraint("CK_ActivityProblem_Weights", "[CorrectnessWeight] + [QualityWeight] = 1");
                    table.ForeignKey(
                        name: "FK_ActivityProblem_Activity_ActivityId",
                        column: x => x.ActivityId,
                        principalTable: "Activity",
                        principalColumn: "ActivityId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ActivityProblem_Problem_ProblemId",
                        column: x => x.ProblemId,
                        principalTable: "Problem",
                        principalColumn: "ProblemId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ActivityProblem_Rubric_RubricId",
                        column: x => x.RubricId,
                        principalTable: "Rubric",
                        principalColumn: "RubricId");
                });

            migrationBuilder.CreateTable(
                name: "ProblemLanguage",
                columns: table => new
                {
                    ProblemId = table.Column<int>(type: "int", nullable: false),
                    LanguageId = table.Column<byte>(type: "tinyint", nullable: false),
                    StarterCode = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Template = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    HarnessCode = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ReferenceSolution = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProblemLanguage", x => new { x.ProblemId, x.LanguageId });
                    table.ForeignKey(
                        name: "FK_ProblemLanguage_Language_LanguageId",
                        column: x => x.LanguageId,
                        principalTable: "Language",
                        principalColumn: "LanguageId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProblemLanguage_Problem_ProblemId",
                        column: x => x.ProblemId,
                        principalTable: "Problem",
                        principalColumn: "ProblemId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TestCase",
                columns: table => new
                {
                    TestCaseId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProblemId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Input = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ExpectedOutput = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsSample = table.Column<bool>(type: "bit", nullable: false),
                    Weight = table.Column<int>(type: "int", nullable: false),
                    CompareMode = table.Column<byte>(type: "tinyint", nullable: false),
                    FloatEpsilon = table.Column<double>(type: "float", nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TestCase", x => x.TestCaseId);
                    table.ForeignKey(
                        name: "FK_TestCase_Problem_ProblemId",
                        column: x => x.ProblemId,
                        principalTable: "Problem",
                        principalColumn: "ProblemId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SessionStudent",
                columns: table => new
                {
                    SessionStudentId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    LabSessionId = table.Column<int>(type: "int", nullable: false),
                    StudentId = table.Column<int>(type: "int", nullable: false),
                    MachineName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    IpAddress = table.Column<string>(type: "varchar(45)", unicode: false, maxLength: 45, nullable: true),
                    JoinedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastHeartbeatAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TotalScore = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SessionStudent", x => x.SessionStudentId);
                    table.ForeignKey(
                        name: "FK_SessionStudent_LabSession_LabSessionId",
                        column: x => x.LabSessionId,
                        principalTable: "LabSession",
                        principalColumn: "LabSessionId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SessionStudent_Student_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Student",
                        principalColumn: "StudentId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Blank",
                columns: table => new
                {
                    BlankId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProblemId = table.Column<int>(type: "int", nullable: false),
                    LanguageId = table.Column<byte>(type: "tinyint", nullable: false),
                    BlankNo = table.Column<int>(type: "int", nullable: false),
                    MatchMode = table.Column<byte>(type: "tinyint", nullable: false),
                    AcceptedPattern = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Hint = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Blank", x => x.BlankId);
                    table.ForeignKey(
                        name: "FK_Blank_ProblemLanguage_ProblemId_LanguageId",
                        columns: x => new { x.ProblemId, x.LanguageId },
                        principalTable: "ProblemLanguage",
                        principalColumns: new[] { "ProblemId", "LanguageId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CodeSnapshot",
                columns: table => new
                {
                    CodeSnapshotId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SessionStudentId = table.Column<int>(type: "int", nullable: false),
                    ProblemId = table.Column<int>(type: "int", nullable: false),
                    LanguageId = table.Column<byte>(type: "tinyint", nullable: false),
                    CapturedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SourceCode = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CodeSnapshot", x => x.CodeSnapshotId);
                    table.ForeignKey(
                        name: "FK_CodeSnapshot_Language_LanguageId",
                        column: x => x.LanguageId,
                        principalTable: "Language",
                        principalColumn: "LanguageId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CodeSnapshot_Problem_ProblemId",
                        column: x => x.ProblemId,
                        principalTable: "Problem",
                        principalColumn: "ProblemId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CodeSnapshot_SessionStudent_SessionStudentId",
                        column: x => x.SessionStudentId,
                        principalTable: "SessionStudent",
                        principalColumn: "SessionStudentId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Submission",
                columns: table => new
                {
                    SubmissionId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SessionStudentId = table.Column<int>(type: "int", nullable: false),
                    ProblemId = table.Column<int>(type: "int", nullable: false),
                    LanguageId = table.Column<byte>(type: "tinyint", nullable: false),
                    SourceCode = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SubmittedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Verdict = table.Column<byte>(type: "tinyint", nullable: false),
                    Score = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    CompileOutput = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    MaxRuntimeMs = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Submission", x => x.SubmissionId);
                    table.ForeignKey(
                        name: "FK_Submission_Language_LanguageId",
                        column: x => x.LanguageId,
                        principalTable: "Language",
                        principalColumn: "LanguageId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Submission_Problem_ProblemId",
                        column: x => x.ProblemId,
                        principalTable: "Problem",
                        principalColumn: "ProblemId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Submission_SessionStudent_SessionStudentId",
                        column: x => x.SessionStudentId,
                        principalTable: "SessionStudent",
                        principalColumn: "SessionStudentId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Violation",
                columns: table => new
                {
                    ViolationId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SessionStudentId = table.Column<int>(type: "int", nullable: false),
                    OccurredAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Type = table.Column<byte>(type: "tinyint", nullable: false),
                    Details = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Violation", x => x.ViolationId);
                    table.ForeignKey(
                        name: "FK_Violation_SessionStudent_SessionStudentId",
                        column: x => x.SessionStudentId,
                        principalTable: "SessionStudent",
                        principalColumn: "SessionStudentId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AiEvaluation",
                columns: table => new
                {
                    AiEvaluationId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SubmissionId = table.Column<long>(type: "bigint", nullable: false),
                    RubricId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    Provider = table.Column<byte>(type: "tinyint", nullable: true),
                    ModelId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    PromptVersion = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    QualityPoints = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: true),
                    QualityMax = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: true),
                    Summary = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    StrengthsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ImprovementsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RawResponse = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    InputTokens = table.Column<int>(type: "int", nullable: true),
                    OutputTokens = table.Column<int>(type: "int", nullable: true),
                    DurationMs = table.Column<int>(type: "int", nullable: true),
                    Attempts = table.Column<byte>(type: "tinyint", nullable: false),
                    QueuedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiEvaluation", x => x.AiEvaluationId);
                    table.ForeignKey(
                        name: "FK_AiEvaluation_Rubric_RubricId",
                        column: x => x.RubricId,
                        principalTable: "Rubric",
                        principalColumn: "RubricId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AiEvaluation_Submission_SubmissionId",
                        column: x => x.SubmissionId,
                        principalTable: "Submission",
                        principalColumn: "SubmissionId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ClarificationRequest",
                columns: table => new
                {
                    ClarificationRequestId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SubmissionId = table.Column<long>(type: "bigint", nullable: false),
                    StudentMessage = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    TeacherReply = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RepliedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClarificationRequest", x => x.ClarificationRequestId);
                    table.ForeignKey(
                        name: "FK_ClarificationRequest_Submission_SubmissionId",
                        column: x => x.SubmissionId,
                        principalTable: "Submission",
                        principalColumn: "SubmissionId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SubmissionResult",
                columns: table => new
                {
                    SubmissionId = table.Column<long>(type: "bigint", nullable: false),
                    TestCaseId = table.Column<int>(type: "int", nullable: false),
                    Verdict = table.Column<byte>(type: "tinyint", nullable: false),
                    RuntimeMs = table.Column<int>(type: "int", nullable: false),
                    MemoryKb = table.Column<int>(type: "int", nullable: false),
                    ActualOutput = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubmissionResult", x => new { x.SubmissionId, x.TestCaseId });
                    table.ForeignKey(
                        name: "FK_SubmissionResult_Submission_SubmissionId",
                        column: x => x.SubmissionId,
                        principalTable: "Submission",
                        principalColumn: "SubmissionId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SubmissionResult_TestCase_TestCaseId",
                        column: x => x.TestCaseId,
                        principalTable: "TestCase",
                        principalColumn: "TestCaseId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SubmissionReview",
                columns: table => new
                {
                    SubmissionId = table.Column<long>(type: "bigint", nullable: false),
                    ReviewedBy = table.Column<int>(type: "int", nullable: false),
                    CorrectnessScore = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    AiQualityScore = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    FinalQualityScore = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    FinalScore = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    TeacherComment = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    ReturnedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    StudentViewedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubmissionReview", x => x.SubmissionId);
                    table.ForeignKey(
                        name: "FK_SubmissionReview_Submission_SubmissionId",
                        column: x => x.SubmissionId,
                        principalTable: "Submission",
                        principalColumn: "SubmissionId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubmissionReview_Teacher_ReviewedBy",
                        column: x => x.ReviewedBy,
                        principalTable: "Teacher",
                        principalColumn: "TeacherId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AiCriterionScore",
                columns: table => new
                {
                    AiEvaluationId = table.Column<long>(type: "bigint", nullable: false),
                    CriterionId = table.Column<int>(type: "int", nullable: false),
                    Score = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    Justification = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiCriterionScore", x => new { x.AiEvaluationId, x.CriterionId });
                    table.ForeignKey(
                        name: "FK_AiCriterionScore_AiEvaluation_AiEvaluationId",
                        column: x => x.AiEvaluationId,
                        principalTable: "AiEvaluation",
                        principalColumn: "AiEvaluationId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AiCriterionScore_RubricCriterion_CriterionId",
                        column: x => x.CriterionId,
                        principalTable: "RubricCriterion",
                        principalColumn: "CriterionId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AiLineComment",
                columns: table => new
                {
                    AiLineCommentId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AiEvaluationId = table.Column<long>(type: "bigint", nullable: false),
                    StartLine = table.Column<int>(type: "int", nullable: false),
                    EndLine = table.Column<int>(type: "int", nullable: false),
                    Severity = table.Column<byte>(type: "tinyint", nullable: false),
                    Comment = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    IsTeacherAdded = table.Column<bool>(type: "bit", nullable: false),
                    IsHidden = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiLineComment", x => x.AiLineCommentId);
                    table.ForeignKey(
                        name: "FK_AiLineComment_AiEvaluation_AiEvaluationId",
                        column: x => x.AiEvaluationId,
                        principalTable: "AiEvaluation",
                        principalColumn: "AiEvaluationId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "Difficulty",
                columns: new[] { "DifficultyId", "ColorHex", "DefaultPoints", "DefaultTimeLimitMs", "Description", "Name" },
                values: new object[,]
                {
                    { (byte)1, "#22C55E", 5m, 1000, "One concept, almost no logic: print, read, a single formula.", "Super Easy" },
                    { (byte)2, "#84CC16", 10m, 1000, "One concept with a simple decision or loop.", "Easy" },
                    { (byte)3, "#EAB308", 15m, 1000, "Two concepts combined, e.g. a loop with a condition.", "Mild" },
                    { (byte)4, "#F59E0B", 20m, 1500, "Several steps; arrays/strings or a few small methods/classes.", "Average" },
                    { (byte)5, "#F97316", 25m, 1500, "Multi-step logic or a small class design with edge cases.", "Mid Average" },
                    { (byte)6, "#EF4444", 35m, 2000, "Non-obvious algorithm or a multi-class design (inheritance, interfaces).", "Hard" },
                    { (byte)7, "#A855F7", 45m, 2000, "Combines several advanced topics; careful efficiency or design needed.", "Extra Hard" },
                    { (byte)8, "#7C3AED", 60m, 3000, "Contest-level: efficient algorithms and many edge cases.", "Super Hard" }
                });

            migrationBuilder.InsertData(
                table: "Language",
                columns: new[] { "LanguageId", "CompileCommand", "FileName", "Name", "RunCommand", "SyntaxDefinition", "TimeMultiplier" },
                values: new object[,]
                {
                    { (byte)1, "gcc main.c -O2 -std=c17 -static -o main.exe -lm", "main.c", "C", "main.exe", "C", 1m },
                    { (byte)2, "g++ main.cpp -O2 -std=c++17 -static -o main.exe", "main.cpp", "C++", "main.exe", "C++", 1m },
                    { (byte)3, "Roslyn (in-process) main.cs → main.dll", "main.cs", "C#", "dotnet main.dll", "C#", 1.5m },
                    { (byte)4, "javac -encoding UTF-8 Main.java", "Main.java", "Java", "java -Xmx256m -Xss64m -XX:+UseSerialGC -cp . Main", "Java", 2m },
                    { (byte)5, "python -I -B -X utf8 -m py_compile main.py", "main.py", "Python", "python -I -B -X utf8 main.py", "Python", 3m },
                    { (byte)6, "php -n -l main.php", "main.php", "PHP", "php -n -d display_errors=stderr main.php", "PHP", 3m },
                    { (byte)7, "node --check main.js", "main.js", "JavaScript", "node main.js", "JavaScript", 2m }
                });

            migrationBuilder.InsertData(
                table: "Rubric",
                columns: new[] { "RubricId", "CreatedBy", "IsDefault", "Module", "Name" },
                values: new object[,]
                {
                    { 1, null, true, null, "General default" },
                    { 2, null, true, (byte)1, "Procedural default" },
                    { 3, null, true, (byte)2, "OOP default" },
                    { 4, null, true, (byte)3, "Event-driven default" }
                });

            migrationBuilder.InsertData(
                table: "RubricCriterion",
                columns: new[] { "CriterionId", "Description", "MaxPoints", "Name", "RubricId", "SortOrder" },
                values: new object[,]
                {
                    { 1, "Meaningful identifiers; the language's naming conventions (C# .NET guidelines, Java camelCase/PascalCase, Python PEP 8, PHP PSR-12, JS camelCase with const/let); consistent indentation.", 6, "Readability and naming", 1, 1 },
                    { 2, "Logic split into functions/methods; no copy-pasted blocks; no 'god' main.", 6, "Structure and modularity", 1, 2 },
                    { 3, "No unnecessary loops or recomputation; appropriate data structures; reasonable time complexity.", 6, "Efficiency", 1, 3 },
                    { 4, "Handles edge cases (empty input, zero, negatives, bounds); validates input; avoids crashes.", 6, "Robustness", 1, 4 },
                    { 5, "Helpful comments where the logic isn't obvious, without over-commenting.", 6, "Documentation", 1, 5 },
                    { 6, "Meaningful identifiers; the language's naming conventions (C# .NET guidelines, Java camelCase/PascalCase, Python PEP 8, PHP PSR-12, JS camelCase with const/let); consistent indentation.", 6, "Readability and naming", 2, 1 },
                    { 7, "Logic split into functions/methods; no copy-pasted blocks; no 'god' main.", 6, "Structure and modularity", 2, 2 },
                    { 8, "No unnecessary loops or recomputation; appropriate data structures; reasonable time complexity.", 3, "Efficiency", 2, 3 },
                    { 9, "Handles edge cases (empty input, zero, negatives, bounds); validates input; avoids crashes.", 6, "Robustness", 2, 4 },
                    { 10, "Helpful comments where the logic isn't obvious, without over-commenting.", 3, "Documentation", 2, 5 },
                    { 11, "Correct choice of control structures (for vs while, switch vs if), proper function decomposition, no global variables.", 6, "Procedural design", 2, 6 },
                    { 12, "Meaningful identifiers; the language's naming conventions (C# .NET guidelines, Java camelCase/PascalCase, Python PEP 8, PHP PSR-12, JS camelCase with const/let); consistent indentation.", 6, "Readability and naming", 3, 1 },
                    { 13, "Logic split into functions/methods; no copy-pasted blocks; no 'god' main.", 6, "Structure and modularity", 3, 2 },
                    { 14, "No unnecessary loops or recomputation; appropriate data structures; reasonable time complexity.", 3, "Efficiency", 3, 3 },
                    { 15, "Handles edge cases (empty input, zero, negatives, bounds); validates input; avoids crashes.", 6, "Robustness", 3, 4 },
                    { 16, "Helpful comments where the logic isn't obvious, without over-commenting.", 3, "Documentation", 3, 5 },
                    { 17, "Encapsulation (private fields + accessors), inheritance vs composition chosen well, polymorphism used correctly, one responsibility per class.", 6, "Object-oriented design", 3, 6 },
                    { 18, "Meaningful identifiers; the language's naming conventions (C# .NET guidelines, Java camelCase/PascalCase, Python PEP 8, PHP PSR-12, JS camelCase with const/let); consistent indentation.", 6, "Readability and naming", 4, 1 },
                    { 19, "Logic split into functions/methods; no copy-pasted blocks; no 'god' main.", 6, "Structure and modularity", 4, 2 },
                    { 20, "No unnecessary loops or recomputation; appropriate data structures; reasonable time complexity.", 3, "Efficiency", 4, 3 },
                    { 21, "Handles edge cases (empty input, zero, negatives, bounds); validates input; avoids crashes.", 6, "Robustness", 4, 4 },
                    { 22, "Helpful comments where the logic isn't obvious, without over-commenting.", 3, "Documentation", 4, 5 },
                    { 23, "Correct subscribe/unsubscribe, null-safe event invocation (?.Invoke), loose coupling between publisher and subscriber, meaningful event args.", 6, "Event handling", 4, 6 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Activity_TeacherId",
                table: "Activity",
                column: "TeacherId");

            migrationBuilder.CreateIndex(
                name: "IX_ActivityProblem_ProblemId",
                table: "ActivityProblem",
                column: "ProblemId");

            migrationBuilder.CreateIndex(
                name: "IX_ActivityProblem_RubricId",
                table: "ActivityProblem",
                column: "RubricId");

            migrationBuilder.CreateIndex(
                name: "IX_AiCriterionScore_CriterionId",
                table: "AiCriterionScore",
                column: "CriterionId");

            migrationBuilder.CreateIndex(
                name: "IX_AiEvaluation_RubricId",
                table: "AiEvaluation",
                column: "RubricId");

            migrationBuilder.CreateIndex(
                name: "IX_AiEvaluation_Status",
                table: "AiEvaluation",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_AiEvaluation_SubmissionId",
                table: "AiEvaluation",
                column: "SubmissionId");

            migrationBuilder.CreateIndex(
                name: "IX_AiLineComment_AiEvaluationId",
                table: "AiLineComment",
                column: "AiEvaluationId");

            migrationBuilder.CreateIndex(
                name: "IX_AppUser_Email",
                table: "AppUser",
                column: "Email",
                unique: true,
                filter: "[Email] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AppUser_Username",
                table: "AppUser",
                column: "Username",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Blank_ProblemId_LanguageId_BlankNo",
                table: "Blank",
                columns: new[] { "ProblemId", "LanguageId", "BlankNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClarificationRequest_SubmissionId",
                table: "ClarificationRequest",
                column: "SubmissionId");

            migrationBuilder.CreateIndex(
                name: "IX_CodeSnapshot_LanguageId",
                table: "CodeSnapshot",
                column: "LanguageId");

            migrationBuilder.CreateIndex(
                name: "IX_CodeSnapshot_ProblemId",
                table: "CodeSnapshot",
                column: "ProblemId");

            migrationBuilder.CreateIndex(
                name: "IX_CodeSnapshot_SessionStudentId_ProblemId_CapturedAt",
                table: "CodeSnapshot",
                columns: new[] { "SessionStudentId", "ProblemId", "CapturedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_LabSession_ActivityId",
                table: "LabSession",
                column: "ActivityId");

            migrationBuilder.CreateIndex(
                name: "IX_LabSession_SectionId",
                table: "LabSession",
                column: "SectionId");

            migrationBuilder.CreateIndex(
                name: "IX_LabSession_SessionPin_Status",
                table: "LabSession",
                columns: new[] { "SessionPin", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Problem_CreatedBy",
                table: "Problem",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_Problem_DifficultyId",
                table: "Problem",
                column: "DifficultyId");

            migrationBuilder.CreateIndex(
                name: "IX_Problem_ExternalKey",
                table: "Problem",
                column: "ExternalKey",
                unique: true,
                filter: "[ExternalKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Problem_TopicId_DifficultyId",
                table: "Problem",
                columns: new[] { "TopicId", "DifficultyId" });

            migrationBuilder.CreateIndex(
                name: "IX_ProblemLanguage_LanguageId",
                table: "ProblemLanguage",
                column: "LanguageId");

            migrationBuilder.CreateIndex(
                name: "IX_Rubric_CreatedBy",
                table: "Rubric",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_RubricCriterion_RubricId",
                table: "RubricCriterion",
                column: "RubricId");

            migrationBuilder.CreateIndex(
                name: "IX_Section_EnrollmentCode",
                table: "Section",
                column: "EnrollmentCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Section_TeacherId",
                table: "Section",
                column: "TeacherId");

            migrationBuilder.CreateIndex(
                name: "IX_SessionStudent_LabSessionId_StudentId",
                table: "SessionStudent",
                columns: new[] { "LabSessionId", "StudentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SessionStudent_StudentId",
                table: "SessionStudent",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_Student_SectionId_StudentNumber",
                table: "Student",
                columns: new[] { "SectionId", "StudentNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Student_UserId",
                table: "Student",
                column: "UserId",
                unique: true,
                filter: "[UserId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Submission_LanguageId",
                table: "Submission",
                column: "LanguageId");

            migrationBuilder.CreateIndex(
                name: "IX_Submission_ProblemId",
                table: "Submission",
                column: "ProblemId");

            migrationBuilder.CreateIndex(
                name: "IX_Submission_SessionStudentId_ProblemId",
                table: "Submission",
                columns: new[] { "SessionStudentId", "ProblemId" });

            migrationBuilder.CreateIndex(
                name: "IX_SubmissionResult_TestCaseId",
                table: "SubmissionResult",
                column: "TestCaseId");

            migrationBuilder.CreateIndex(
                name: "IX_SubmissionReview_ReviewedBy",
                table: "SubmissionReview",
                column: "ReviewedBy");

            migrationBuilder.CreateIndex(
                name: "IX_SubmissionReview_Status",
                table: "SubmissionReview",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_Teacher_UserId",
                table: "Teacher",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TeacherInvite_CreatedBy",
                table: "TeacherInvite",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_TeacherInvite_UsedByUserId",
                table: "TeacherInvite",
                column: "UsedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_TestCase_ProblemId_SortOrder",
                table: "TestCase",
                columns: new[] { "ProblemId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_Topic_Code",
                table: "Topic",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Topic_LanguageId",
                table: "Topic",
                column: "LanguageId");

            migrationBuilder.CreateIndex(
                name: "IX_Violation_SessionStudentId_OccurredAt",
                table: "Violation",
                columns: new[] { "SessionStudentId", "OccurredAt" });

            // §14.3 reporting views (vw_DifficultyCalibration reads vw_ProblemStats, so it is created last).
            migrationBuilder.Sql(ViewSql.SessionGradebook);
            migrationBuilder.Sql(ViewSql.ProblemStats);
            migrationBuilder.Sql(ViewSql.DifficultyCalibration);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP VIEW IF EXISTS vw_DifficultyCalibration;");
            migrationBuilder.Sql("DROP VIEW IF EXISTS vw_ProblemStats;");
            migrationBuilder.Sql("DROP VIEW IF EXISTS vw_SessionGradebook;");

            migrationBuilder.DropTable(
                name: "ActivityProblem");

            migrationBuilder.DropTable(
                name: "AiCriterionScore");

            migrationBuilder.DropTable(
                name: "AiLineComment");

            migrationBuilder.DropTable(
                name: "AppSetting");

            migrationBuilder.DropTable(
                name: "Blank");

            migrationBuilder.DropTable(
                name: "ClarificationRequest");

            migrationBuilder.DropTable(
                name: "CodeSnapshot");

            migrationBuilder.DropTable(
                name: "SubmissionResult");

            migrationBuilder.DropTable(
                name: "SubmissionReview");

            migrationBuilder.DropTable(
                name: "TeacherInvite");

            migrationBuilder.DropTable(
                name: "Violation");

            migrationBuilder.DropTable(
                name: "RubricCriterion");

            migrationBuilder.DropTable(
                name: "AiEvaluation");

            migrationBuilder.DropTable(
                name: "ProblemLanguage");

            migrationBuilder.DropTable(
                name: "TestCase");

            migrationBuilder.DropTable(
                name: "Rubric");

            migrationBuilder.DropTable(
                name: "Submission");

            migrationBuilder.DropTable(
                name: "Problem");

            migrationBuilder.DropTable(
                name: "SessionStudent");

            migrationBuilder.DropTable(
                name: "Difficulty");

            migrationBuilder.DropTable(
                name: "Topic");

            migrationBuilder.DropTable(
                name: "LabSession");

            migrationBuilder.DropTable(
                name: "Student");

            migrationBuilder.DropTable(
                name: "Language");

            migrationBuilder.DropTable(
                name: "Activity");

            migrationBuilder.DropTable(
                name: "Section");

            migrationBuilder.DropTable(
                name: "Teacher");

            migrationBuilder.DropTable(
                name: "AppUser");
        }
    }
}
