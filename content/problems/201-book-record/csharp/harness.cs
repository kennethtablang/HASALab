public static class HasaHarness
{
    public static void Main()
    {
        int current = int.Parse(Console.ReadLine()!);
        int n = int.Parse(Console.ReadLine()!);
        for (int i = 0; i < n; i++)
        {
            string[] p = Console.ReadLine()!.Split('|');
            var book = new Book(p[0], p[1], int.Parse(p[2]));
            Console.WriteLine(book.Describe() + (book.IsClassic(current) ? " [classic]" : ""));
        }
    }
}
