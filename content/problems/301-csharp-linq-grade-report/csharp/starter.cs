// Read every student into a list, then answer each question with a LINQ query.
int n = int.Parse(Console.ReadLine()!);
var students = new List<Student>();
for (int i = 0; i < n; i++)
{
    string[] f = Console.ReadLine()!.Split('|');
    students.Add(new Student(f[0], f[1], int.Parse(f[2])));
}

// TODO: group by section (ordered by section), find the top student and count passes
// students.GroupBy(...)

// TODO: the honor roll: grade >= 90, best first, ties by name
Console.WriteLine("Honor roll: none");

record Student(string Name, string Section, int Grade);
