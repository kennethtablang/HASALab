using ClosedXML.Excel;
using HasaLab.Core.Languages;

namespace HasaLab.Hub.Teaching;

/// <summary>
/// FR-T-23: the session's results as an Excel workbook: the gradebook (scores, attempts, total, status), problem
/// statistics and, when given, the similarity check. Text cells are written as text, so a name that starts with
/// "=" stays a name and is never run as a formula.
/// </summary>
public static class GradebookExcel
{
    public static void Write(Gradebook book, IReadOnlyList<ProblemStats> stats, SimilarityReport? similarity, Stream output)
    {
        using var workbook = new XLWorkbook();
        var session = book.Session;
        var title = $"{session.ActivityTitle} · {session.SectionCode}" +
                    (session.StartedAt is { } started ? $" · {DateTime.SpecifyKind(started, DateTimeKind.Utc).ToLocalTime():yyyy-MM-dd HH:mm}" : "");

        // ── Gradebook ──
        var sheet = workbook.Worksheets.Add("Gradebook");
        Text(sheet.Cell(1, 1), title).Style.Font.SetBold().Font.SetFontSize(13);
        var headers = new List<string> { "Student No.", "Name" };
        foreach (var p in book.Problems) { headers.Add($"{p.Code} {p.Title} ({p.Points:0.##})"); headers.Add($"{p.Code} attempts"); }
        headers.Add($"Total ({book.MaxTotal:0.##})");
        headers.Add("Status");
        for (var c = 0; c < headers.Count; c++) Text(sheet.Cell(3, c + 1), headers[c]);
        var header = sheet.Range(3, 1, 3, headers.Count);
        header.Style.Font.SetBold().Fill.SetBackgroundColor(XLColor.FromHtml("#E6F4F1"));
        var row = 4;
        foreach (var r in book.Rows)
        {
            Text(sheet.Cell(row, 1), r.StudentNumber);
            Text(sheet.Cell(row, 2), r.Name);
            var col = 3;
            foreach (var cell in r.Cells)
            {
                if (cell.BestScore is { } score) sheet.Cell(row, col).Value = score;
                if (cell.Solved) sheet.Cell(row, col).Style.Font.SetFontColor(XLColor.FromHtml("#15803D"));
                sheet.Cell(row, col + 1).Value = cell.Attempts;
                col += 2;
            }
            sheet.Cell(row, col).Value = r.Total;
            sheet.Cell(row, col).Style.Font.SetBold();
            Text(sheet.Cell(row, col + 1), r.Joined ? "joined" : "absent");
            row++;
        }
        sheet.SheetView.FreezeRows(3);
        sheet.Columns().AdjustToContents(1, row, 8, 60);

        // ── Problems ──
        var problems = workbook.Worksheets.Add("Problems");
        string[] statHeaders = ["Problem", "Title", "Joined", "Attempted", "Solved", "Solve rate", "Avg attempts", "Most common verdict", "Median minutes to solve", "By language"];
        for (var c = 0; c < statHeaders.Length; c++) Text(problems.Cell(1, c + 1), statHeaders[c]);
        problems.Range(1, 1, 1, statHeaders.Length).Style.Font.SetBold().Fill.SetBackgroundColor(XLColor.FromHtml("#E6F4F1"));
        row = 2;
        foreach (var s in stats)
        {
            Text(problems.Cell(row, 1), s.Code);
            Text(problems.Cell(row, 2), s.Title);
            problems.Cell(row, 3).Value = s.Joined;
            problems.Cell(row, 4).Value = s.Attempted;
            problems.Cell(row, 5).Value = s.Solved;
            problems.Cell(row, 6).Value = s.SolveRate;
            problems.Cell(row, 6).Style.NumberFormat.Format = "0%";
            problems.Cell(row, 7).Value = Math.Round(s.AverageAttempts, 2);
            Text(problems.Cell(row, 8), s.MostCommonVerdict?.ToString() ?? "");
            if (s.MedianMinutesToSolve is { } m) problems.Cell(row, 9).Value = Math.Round(m, 1);
            Text(problems.Cell(row, 10), string.Join("; ", s.Languages.Select(l => $"{LanguageInfo.Get(l.Language).Name} {l.Accepted}/{l.Submissions}")));
            row++;
        }
        problems.Columns().AdjustToContents(1, row, 8, 60);

        // ── Similarity ──
        if (similarity is not null)
        {
            var sim = workbook.Worksheets.Add("Similarity");
            Text(sim.Cell(1, 1), $"Accepted programs at least {similarity.Threshold:0%} alike (a reason to look, not proof). {similarity.Compared} compared, {similarity.TooShort} too short to judge.");
            string[] simHeaders = ["Problem", "Language", "Similarity", "First (earlier)", "Submitted", "Second", "Submitted"];
            for (var c = 0; c < simHeaders.Length; c++) Text(sim.Cell(3, c + 1), simHeaders[c]);
            sim.Range(3, 1, 3, simHeaders.Length).Style.Font.SetBold().Fill.SetBackgroundColor(XLColor.FromHtml("#FEF3C7"));
            row = 4;
            foreach (var p in similarity.Pairs)
            {
                Text(sim.Cell(row, 1), p.ProblemCode);
                Text(sim.Cell(row, 2), LanguageInfo.Get(p.Language).Name);
                sim.Cell(row, 3).Value = p.Similarity;
                sim.Cell(row, 3).Style.NumberFormat.Format = "0%";
                Text(sim.Cell(row, 4), $"{p.First.Name} ({p.First.StudentNumber})");
                sim.Cell(row, 5).Value = DateTime.SpecifyKind(p.First.SubmittedAt, DateTimeKind.Utc).ToLocalTime();
                Text(sim.Cell(row, 6), $"{p.Second.Name} ({p.Second.StudentNumber})");
                sim.Cell(row, 7).Value = DateTime.SpecifyKind(p.Second.SubmittedAt, DateTimeKind.Utc).ToLocalTime();
                row++;
            }
            sim.Columns().AdjustToContents(3, row, 8, 60);
        }

        workbook.SaveAs(output);
    }

    /// <summary>Always text: no formulas from student names (formula injection).</summary>
    private static IXLCell Text(IXLCell cell, string value)
    {
        cell.SetValue(value);   // ClosedXML stores a string as text; only FormulaA1 makes a formula
        return cell;
    }
}
