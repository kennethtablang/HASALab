public static class HasaHarness
{
    public static void Main()
    {
        var calc = new Calculator();
        int q = int.Parse(Console.ReadLine()!);
        for (int i = 0; i < q; i++)
        {
            string line = Console.ReadLine()!;
            string[] p = line.Split(' ');
            int[] Ints(int from, int n) => p.Skip(from).Take(n).Select(int.Parse).ToArray();
            if (p[0] == "add" && p.Length == 3) Console.WriteLine(calc.Add(int.Parse(p[1]), int.Parse(p[2])));
            else if (p[0] == "add") Console.WriteLine(calc.Add(int.Parse(p[1]), int.Parse(p[2]), int.Parse(p[3])));
            else if (p[0] == "join") Console.WriteLine(calc.Add(p[1], p[2]));
            else if (p[0] == "sum") Console.WriteLine(calc.Add(Ints(2, int.Parse(p[1]))));
            else if (p[1] == "int") Console.WriteLine(calc.Describe(int.Parse(p[2])));
            else if (p[1] == "text") Console.WriteLine(calc.Describe(line["describe text ".Length..]));
            else Console.WriteLine(calc.Describe(Ints(3, int.Parse(p[2]))));
        }
    }
}
