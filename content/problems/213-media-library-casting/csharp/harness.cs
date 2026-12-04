public static class HasaHarness
{
    public static void Main()
    {
        int n = int.Parse(Console.ReadLine()!);
        var items = new List<MediaItem>();
        for (int i = 0; i < n; i++)
        {
            string[] f = Console.ReadLine()!.Split('|');
            items.Add(f[0] switch
            {
                "book" => new Book(f[1], int.Parse(f[2])),
                "movie" => new Movie(f[1], int.Parse(f[2])),
                "song" => new Song(f[1], int.Parse(f[2]), f[3]),
                _ => new MediaItem(f[1]),
            });
        }
        int q = int.Parse(Console.ReadLine()!);
        for (int i = 0; i < q; i++)
        {
            string line = Console.ReadLine()!;
            int sp = line.IndexOf(' ');
            string word = sp < 0 ? line : line[..sp];
            string rest = sp < 0 ? "" : line[(sp + 1)..];
            switch (word)
            {
                case "describe": Console.WriteLine(Library.Describe(items[int.Parse(rest) - 1])); break;
                case "pages":
                    int pages = Library.PagesOf(items[int.Parse(rest) - 1]);
                    Console.WriteLine(pages == -1 ? "not a book" : pages.ToString());
                    break;
                case "totals":
                    int s = Library.TotalPlaySeconds(items);
                    Console.WriteLine($"Pages: {Library.TotalPages(items)} | Play time: {s / 60} min {s % 60} s");
                    break;
                case "artist": Console.WriteLine($"{Library.CountByArtist(items, rest)} song(s) by {rest}"); break;
            }
        }
    }
}
