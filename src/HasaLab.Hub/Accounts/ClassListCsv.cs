using System.Text;

namespace HasaLab.Hub.Accounts;

/// <summary>
/// Reads a class list exported from a registrar system or Excel (FR-T-02): columns Student Number, Last name,
/// First name and (optional) Middle initial, comma- or semicolon-separated, with or without a header row,
/// with "quoted, values". A single "Name" column in "Last, First M." form also works.
/// </summary>
public static class ClassListCsv
{
    public sealed record Result(IReadOnlyList<ClassListRow> Rows, IReadOnlyList<string> Problems);

    public static Result Parse(string text)
    {
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n')
            .Select((l, i) => (Line: l.Trim().TrimStart('﻿'), Number: i + 1))
            .Where(l => l.Line.Length > 0)
            .ToList();
        var rows = new List<ClassListRow>();
        var problems = new List<string>();
        if (lines.Count == 0) return new Result(rows, problems);

        var separator = lines[0].Line.Count(c => c == ';') > lines[0].Line.Count(c => c == ',') ? ';' : ',';
        var first = Split(lines[0].Line, separator);
        var header = first.Any(c => c.Contains("number", StringComparison.OrdinalIgnoreCase) || c.Contains("name", StringComparison.OrdinalIgnoreCase));
        int number = 0, last = 1, given = 2, middle = 3, full = -1;
        if (header)
        {
            int Find(params string[] keys) => Array.FindIndex(first, c => keys.Any(k => c.Replace(" ", "").Contains(k, StringComparison.OrdinalIgnoreCase)));
            number = Find("studentnumber", "studentno", "idnumber", "number", "id");
            last = Find("lastname", "surname", "familyname");
            given = Find("firstname", "givenname");
            middle = Find("middleinitial", "mi", "middlename");
            full = last < 0 && given < 0 ? Find("name") : -1;
            if (number < 0 || (full < 0 && (last < 0 || given < 0)))
            {
                problems.Add("The header must have Student Number and Last name/First name (or Name) columns.");
                return new Result(rows, problems);
            }
        }

        foreach (var (line, lineNumber) in lines.Skip(header ? 1 : 0))
        {
            var cells = Split(line, separator);
            string Cell(int i) => i >= 0 && i < cells.Length ? cells[i].Trim() : "";
            string studentNumber = Cell(number), lastName, firstName, mi;
            if (full >= 0)
            {
                // "Dela Cruz, Juan P."
                var name = Cell(full);
                var comma = name.IndexOf(',');
                lastName = comma < 0 ? name : name[..comma].Trim();
                var rest = comma < 0 ? "" : name[(comma + 1)..].Trim();
                var parts = rest.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                var hasInitial = parts.Length > 1 && parts[^1].TrimEnd('.').Length == 1;
                firstName = string.Join(' ', hasInitial ? parts[..^1] : parts);
                mi = hasInitial ? parts[^1].TrimEnd('.') : "";
            }
            else
            {
                (lastName, firstName, mi) = (Cell(last), Cell(given), Cell(middle).TrimEnd('.'));
                if (mi.Length > 3) mi = mi[..1];   // a full middle name → its initial
            }
            if (studentNumber.Length == 0 || lastName.Length == 0 || firstName.Length == 0)
            {
                problems.Add($"Line {lineNumber}: needs a Student Number, last name and first name.");
                continue;
            }
            rows.Add(new ClassListRow(studentNumber, lastName, firstName, mi.Length == 0 ? null : mi));
        }
        return new Result(rows, problems);
    }

    private static string[] Split(string line, char separator)
    {
        var cells = new List<string>();
        var cell = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (c == '"' && quoted && i + 1 < line.Length && line[i + 1] == '"') { cell.Append('"'); i++; }
            else if (c == '"') quoted = !quoted;
            else if (c == separator && !quoted) { cells.Add(cell.ToString()); cell.Clear(); }
            else cell.Append(c);
        }
        cells.Add(cell.ToString());
        return [.. cells];
    }
}
