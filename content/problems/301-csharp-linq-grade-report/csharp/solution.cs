// Read every student into a list, then answer each question with a LINQ query.
int n = int.Parse(Console.ReadLine()!);
var students = new List<Student>();
for (int i = 0; i < n; i++)
{
    string[] f = Console.ReadLine()!.Split('|');
    students.Add(new Student(f[0], f[1], int.Parse(f[2])));
}

var sections = students
    .GroupBy(s => s.Section)
    .OrderBy(g => g.Key, StringComparer.Ordinal);

foreach (var section in sections)
{
    var top = section.OrderByDescending(s => s.Grade).ThenBy(s => s.Name, StringComparer.Ordinal).First();
    int passed = section.Count(s => s.Grade >= 75);
    Console.WriteLine($"Section {section.Key}: {section.Count()} student(s), top {top.Name} ({top.Grade}), passed {passed}");
}

var honors = students
    .Where(s => s.Grade >= 90)
    .OrderByDescending(s => s.Grade)
    .ThenBy(s => s.Name, StringComparer.Ordinal)
    .Select(s => s.Name)
    .ToList();
Console.WriteLine("Honor roll: " + (honors.Count > 0 ? string.Join(", ", honors) : "none"));

record Student(string Name, string Section, int Grade);
