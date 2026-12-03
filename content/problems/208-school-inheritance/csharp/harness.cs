public static class HasaHarness
{
    public static void Main()
    {
        int q = int.Parse(Console.ReadLine()!);
        var people = new List<Person>();
        for (int i = 0; i < q; i++)
        {
            string line = Console.ReadLine()!;
            int sp = line.IndexOf(' ');
            string kind = sp < 0 ? line : line[..sp];
            string[] f = sp < 0 ? [] : line[(sp + 1)..].Split('|');
            switch (kind)
            {
                case "person":
                    var p = new Person(f[0], int.Parse(f[1]));
                    people.Add(p);
                    Console.WriteLine(p.Introduce());
                    break;
                case "student":
                    var s = new Student(f[0], int.Parse(f[1]), f[2], int.Parse(f[3]));
                    people.Add(s);
                    Console.WriteLine(s.Introduce());
                    Console.WriteLine(s.Study());
                    break;
                case "teacher":
                    var t = new Teacher(f[0], int.Parse(f[1]), f[2]);
                    people.Add(t);
                    Console.WriteLine(t.Introduce());
                    Console.WriteLine(t.Teach());
                    break;
                case "promote":
                    var st = (Student)people[int.Parse(f[0]) - 1];
                    Console.WriteLine(st.Promote() ? $"{st.Name} is now in year {st.YearLevel}" : $"{st.Name} is ready to graduate");
                    break;
                case "birthday":
                    foreach (var person in people) person.Birthday();
                    Console.WriteLine("Ages: " + string.Join(", ", people.Select(x => $"{x.Name} {x.Age}")));
                    break;
            }
        }
    }
}
