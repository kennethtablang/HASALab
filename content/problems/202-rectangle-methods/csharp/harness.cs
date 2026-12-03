public static class HasaHarness
{
    public static void Main()
    {
        string[] size = Console.ReadLine()!.Split(' ');
        var r = new Rectangle(int.Parse(size[0]), int.Parse(size[1]));
        int q = int.Parse(Console.ReadLine()!);
        for (int i = 0; i < q; i++)
        {
            string[] p = Console.ReadLine()!.Split(' ');
            switch (p[0])
            {
                case "area": Console.WriteLine(r.Area()); break;
                case "perimeter": Console.WriteLine(r.Perimeter()); break;
                case "square": Console.WriteLine(r.IsSquare() ? "yes" : "no"); break;
                case "scale": r.Scale(int.Parse(p[1])); Console.WriteLine($"{r.Width}x{r.Height}"); break;
                case "fits": Console.WriteLine(r.CanFit(new Rectangle(int.Parse(p[1]), int.Parse(p[2]))) ? "yes" : "no"); break;
            }
        }
    }
}
