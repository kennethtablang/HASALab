namespace HasaLab.Data;

// Keyless entities over the §14.3 views, created by the InitialCreate migration.

/// <summary>vw_SessionGradebook: best score and attempts per student and problem in a session.</summary>
public sealed class SessionGradebookRow
{
    public int LabSessionId { get; set; }
    public string StudentNumber { get; set; } = "";
    public string StudentName { get; set; } = "";
    public string Problem { get; set; } = "";
    public decimal? BestScore { get; set; }
    public int Attempts { get; set; }
    public DateTime? FirstAcceptedAt { get; set; }
}

/// <summary>vw_ProblemStats: how many students attempted and solved each problem.</summary>
public sealed class ProblemStatsRow
{
    public int ProblemId { get; set; }
    public string Title { get; set; } = "";
    public string Topic { get; set; } = "";
    public int StudentsAttempted { get; set; }
    public int StudentsSolved { get; set; }
    public double? SolveRate { get; set; }
    public double? AvgAttempts { get; set; }
}

/// <summary>vw_DifficultyCalibration: is each difficulty level performing as labelled?</summary>
public sealed class DifficultyCalibrationRow
{
    public byte DifficultyId { get; set; }
    public string Difficulty { get; set; } = "";
    public int Problems { get; set; }
    public double? AvgSolveRate { get; set; }
    public double? AvgAttempts { get; set; }
}

public static class ViewSql
{
    public const string SessionGradebook = """
        CREATE VIEW vw_SessionGradebook AS
        SELECT  ls.LabSessionId,
                st.StudentNumber,
                st.LastName + ', ' + st.FirstName AS StudentName,
                p.Title AS Problem,
                MAX(s.Score)                       AS BestScore,
                COUNT(s.SubmissionId)              AS Attempts,
                MIN(CASE WHEN s.Verdict = 0 THEN s.SubmittedAt END) AS FirstAcceptedAt
        FROM    LabSession ls
        JOIN    SessionStudent ss ON ss.LabSessionId = ls.LabSessionId
        JOIN    Student st        ON st.StudentId    = ss.StudentId
        JOIN    ActivityProblem ap ON ap.ActivityId  = ls.ActivityId
        JOIN    Problem p         ON p.ProblemId     = ap.ProblemId
        LEFT JOIN Submission s    ON s.SessionStudentId = ss.SessionStudentId
                                 AND s.ProblemId        = p.ProblemId
        GROUP BY ls.LabSessionId, st.StudentNumber, st.LastName, st.FirstName, p.Title;
        """;

    public const string ProblemStats = """
        CREATE VIEW vw_ProblemStats AS
        SELECT  p.ProblemId, p.Title, t.Code AS Topic,
                COUNT(DISTINCT s.SessionStudentId) AS StudentsAttempted,
                COUNT(DISTINCT CASE WHEN s.Verdict = 0 THEN s.SessionStudentId END) AS StudentsSolved,
                CAST(COUNT(DISTINCT CASE WHEN s.Verdict = 0 THEN s.SessionStudentId END) AS float)
                    / NULLIF(COUNT(DISTINCT s.SessionStudentId), 0) AS SolveRate,
                CAST(COUNT(s.SubmissionId) AS float)
                    / NULLIF(COUNT(DISTINCT s.SessionStudentId), 0) AS AvgAttempts
        FROM    Problem p
        JOIN    Topic t ON t.TopicId = p.TopicId
        LEFT JOIN Submission s ON s.ProblemId = p.ProblemId
        GROUP BY p.ProblemId, p.Title, t.Code;
        """;

    public const string DifficultyCalibration = """
        CREATE VIEW vw_DifficultyCalibration AS
        SELECT  d.DifficultyId, d.Name AS Difficulty,
                COUNT(DISTINCT p.ProblemId) AS Problems,
                AVG(ps.SolveRate)          AS AvgSolveRate,
                AVG(ps.AvgAttempts)        AS AvgAttempts
        FROM    Difficulty d
        LEFT JOIN Problem p         ON p.DifficultyId = d.DifficultyId
        LEFT JOIN vw_ProblemStats ps ON ps.ProblemId  = p.ProblemId
        GROUP BY d.DifficultyId, d.Name;
        """;
}
