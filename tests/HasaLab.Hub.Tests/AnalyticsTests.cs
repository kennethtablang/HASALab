using ClosedXML.Excel;
using HasaLab.Core.Entities;
using HasaLab.Core.Enums;
using HasaLab.Hub.Accounts;
using HasaLab.Hub.Sessions;
using HasaLab.Hub.Teaching;
using Microsoft.EntityFrameworkCore;

namespace HasaLab.Hub.Tests;

/// <summary>Phase 9 (spec 8.3): problem statistics, the similarity check, code playback and the Excel export.</summary>
public class AnalyticsTests(HubFixture hub)
{
    private const string Copied = """
        n = int(input())
        primes = []
        for candidate in range(2, n + 1):
            is_prime = True
            d = 2
            while d * d <= candidate:
                if candidate % d == 0:
                    is_prime = False
                    break
                d += 1
            if is_prime:
                primes.append(candidate)
        print(" ".join(str(p) for p in primes))
        """;

    // Same program, renamed and re-commented.
    private const string Disguised = """
        limit = int(input())  # read the limit
        found = []
        for x in range(2, limit + 1):
            ok = True
            k = 2
            while k * k <= x:
                if x % k == 0:
                    ok = False
                    break
                k += 1
            if ok:
                found.append(x)
        print(", ".join(str(v) for v in found))
        """;

    private const string Sieve = """
        n = int(input())
        sieve = [True] * (n + 1)
        sieve[0:2] = [False, False]
        for i in range(2, int(n ** 0.5) + 1):
            if sieve[i]:
                sieve[i * i::i] = [False] * len(sieve[i * i::i])
        print(" ".join(str(i) for i, flag in enumerate(sieve) if flag))
        """;

    [Fact]
    public async Task Problem_stats_similarity_playback_and_excel_describe_a_session()
    {
        hub.RequireHub();
        var (teacher, section) = await hub.CreateTeacherAsync("AN1");
        await hub.WithAccountsAsync((a, _) => a.ImportClassListAsync(teacher.TeacherId, section.SectionId,
        [
            new ClassListRow("AN-1", "Cruz", "Ana", null), new ClassListRow("AN-2", "Reyes", "Ben", null),
            new ClassListRow("AN-3", "=cmd|' /C calc'!A0", "Cy", null), new ClassListRow("AN-4", "Diaz", "Dee", null),
        ]));
        var (hello, primes) = await hub.WithAccountsAsync(async (_, db) => (
            (await db.Problems.SingleAsync(p => p.ExternalKey!.StartsWith("101-"))).ProblemId,
            (await db.Problems.SingleAsync(p => p.ExternalKey!.StartsWith("111-"))).ProblemId));
        var activity = await hub.WithServiceAsync<ActivityService, int>(a => a.SaveAsync(teacher.TeacherId,
            new ActivityDraft(null, "Analytics", 45, false, false, ShieldTrigger.OnAccepted,
                [new ActivityProblemDraft(hello, 10, []), new ActivityProblemDraft(primes, 20, [])])));
        var session = await hub.WithServiceAsync<SessionService, LabSession>(s => s.StartAsync(teacher.TeacherId, activity, section.SectionId));
        var start = DateTime.UtcNow.AddMinutes(-40);

        // Ana, Ben and Cy joined; Dee didn't. Submissions written straight to the database (no judging needed here).
        var seats = await hub.WithAccountsAsync(async (_, db) =>
        {
            await db.LabSessions.Where(s => s.LabSessionId == session.LabSessionId).ExecuteUpdateAsync(u => u.SetProperty(s => s.StartedAt, start));
            var students = await db.Students.Where(s => s.SectionId == section.SectionId && s.StudentNumber != "AN-4").OrderBy(s => s.StudentNumber).ToListAsync();
            var seatRows = students.Select(s => new SessionStudent { LabSessionId = session.LabSessionId, StudentId = s.StudentId, JoinedAt = start }).ToList();
            db.SessionStudents.AddRange(seatRows);
            await db.SaveChangesAsync();
            Submission Sub(SessionStudent seat, int problem, LanguageId language, Verdict verdict, decimal score, int minute, string code) => new()
            {
                SessionStudentId = seat.SessionStudentId, ProblemId = problem, LanguageId = language, Verdict = verdict, Score = score,
                SubmittedAt = start.AddMinutes(minute), SourceCode = code,
            };
            var (ana, ben, cy) = (seatRows[0], seatRows[1], seatRows[2]);
            db.Submissions.AddRange(
                Sub(ana, hello, LanguageId.Python, Verdict.WrongAnswer, 0, 5, "print('hi')"),
                Sub(ana, hello, LanguageId.Python, Verdict.Accepted, 10, 9, "print(f'Hello, {input()}! Welcome to HASA Lab.')"),
                Sub(ben, hello, LanguageId.Java, Verdict.Accepted, 10, 11, "class Main {}"),
                Sub(cy, hello, LanguageId.Python, Verdict.CompileError, 0, 12, "print("),
                Sub(ana, primes, LanguageId.Python, Verdict.Accepted, 20, 20, Copied),
                Sub(ben, primes, LanguageId.Python, Verdict.Accepted, 20, 31, Disguised),
                Sub(cy, primes, LanguageId.Python, Verdict.Accepted, 20, 33, Sieve));
            db.CodeSnapshots.AddRange(
                new CodeSnapshot { SessionStudentId = ana.SessionStudentId, ProblemId = hello, LanguageId = LanguageId.Python, CapturedAt = start.AddMinutes(2), SourceCode = "print(" },
                new CodeSnapshot { SessionStudentId = ana.SessionStudentId, ProblemId = hello, LanguageId = LanguageId.Python, CapturedAt = start.AddMinutes(7), SourceCode = "print(input())" });
            await db.SaveChangesAsync();
            return seatRows.Select(s => s.SessionStudentId).ToList();
        });

        // ── Problem statistics (FR-T-21) ──
        var stats = await hub.WithServiceAsync<AnalyticsService, IReadOnlyList<ProblemStats>>(a => a.ProblemStatsAsync(teacher.TeacherId, session.LabSessionId));
        var h = stats.Single(s => s.ProblemId == hello);
        Assert.Equal((3, 3, 2), (h.Joined, h.Attempted, h.Solved));
        Assert.Equal(2.0 / 3, h.SolveRate, 3);
        Assert.Equal(4.0 / 3, h.AverageAttempts, 3);
        Assert.Contains(h.MostCommonVerdict, new Verdict?[] { Verdict.WrongAnswer, Verdict.CompileError });
        Assert.Equal(10.0, h.MedianMinutesToSolve!.Value, 1);   // Ana at 9, Ben at 11
        var python = h.Languages.Single(l => l.Language == LanguageId.Python);
        Assert.Equal((2, 3, 1), (python.Students, python.Submissions, python.Accepted));
        Assert.Equal(1.0, h.Languages.Single(l => l.Language == LanguageId.Java).SuccessRate);

        // ── Similarity (FR-T-22): the disguised copy is flagged, the sieve isn't; earlier submission listed first ──
        var report = await hub.WithServiceAsync<AnalyticsService, SimilarityReport>(a => a.SimilarityAsync(teacher.TeacherId, session.LabSessionId));
        var pair = Assert.Single(report.Pairs);
        Assert.Equal((primes, "AN-1", "AN-2"), (pair.ProblemId, pair.First.StudentNumber, pair.Second.StudentNumber));
        Assert.True(pair.Similarity >= 0.85);
        Assert.Equal(2, report.TooShort);   // the two "Hello" programs are too short to judge

        // ── Playback (FR-T-20): Ana's snapshots and submissions on 101, in time order ──
        var timeline = await hub.WithServiceAsync<AnalyticsService, StudentTimeline>(a => a.TimelineAsync(teacher.TeacherId, session.LabSessionId, seats[0]));
        var events = timeline.Problems.Single(p => p.ProblemId == hello).Events;
        // minute 2 snapshot, 5 wrong submission, 7 snapshot, 9 accepted submission
        Assert.Equal(["print(", "print('hi')", "print(input())", "print(f'Hello, {input()}! Welcome to HASA Lab.')"], events.Select(e => e.Code));
        Assert.Equal([false, true, false, true], events.Select(e => e.IsSubmission));
        Assert.Equal(Verdict.Accepted, events[^1].Verdict);
        Assert.Equal(Copied, await hub.WithServiceAsync<AnalyticsService, string>(a => a.SubmissionCodeAsync(teacher.TeacherId, session.LabSessionId, pair.First.SubmissionId)));

        // ── Excel (FR-T-23) ──
        var book = await hub.WithServiceAsync<GradebookService, Gradebook>(g => g.GetAsync(teacher.TeacherId, session.LabSessionId));
        using var file = new MemoryStream();
        GradebookExcel.Write(book, stats, report, file);
        file.Position = 0;
        using var workbook = new XLWorkbook(file);
        Assert.Equal(["Gradebook", "Problems", "Similarity"], workbook.Worksheets.Select(w => w.Name));
        var grades = workbook.Worksheet("Gradebook");
        var anaRow = grades.RowsUsed().Single(r => r.Cell(1).GetString() == "AN-1");
        Assert.Equal(30.0, anaRow.Cells().Last(c => c.DataType == XLDataType.Number).GetDouble());   // total
        var cyRow = grades.RowsUsed().Single(r => r.Cell(1).GetString() == "AN-3");
        Assert.False(cyRow.Cell(2).HasFormula);                                   // "=cmd…" stays text
        Assert.StartsWith("=cmd", cyRow.Cell(2).GetString());
        Assert.Equal("absent", grades.RowsUsed().Single(r => r.Cell(1).GetString() == "AN-4").LastCellUsed().GetString());
        Assert.Equal(pair.Similarity, workbook.Worksheet("Similarity").Cell(4, 3).GetDouble(), 3);

        // Another teacher sees none of it.
        var (other, _) = await hub.CreateTeacherAsync("AN1b");
        await Assert.ThrowsAsync<AccountException>(() => hub.WithServiceAsync<AnalyticsService, IReadOnlyList<ProblemStats>>(a => a.ProblemStatsAsync(other.TeacherId, session.LabSessionId)));
        await Assert.ThrowsAsync<AccountException>(() => hub.WithServiceAsync<AnalyticsService, StudentTimeline>(a => a.TimelineAsync(other.TeacherId, session.LabSessionId, seats[0])));
    }
}
