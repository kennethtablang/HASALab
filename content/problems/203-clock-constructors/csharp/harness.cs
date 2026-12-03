public static class HasaHarness
{
    public static void Main()
    {
        int q = int.Parse(Console.ReadLine()!);
        Clock clock = new Clock();
        for (int i = 0; i < q; i++)
        {
            string[] p = Console.ReadLine()!.Split(' ');
            int[] a = p.Skip(1).Select(int.Parse).ToArray();
            if (p[0] == "tick") clock.Tick(a[0]);
            else if (a.Length == 0) clock = new Clock();
            else if (a.Length == 2) clock = new Clock(a[0], a[1]);
            else clock = new Clock(a[0], a[1], a[2]);
            Console.WriteLine(clock.Format());
        }
    }
}
