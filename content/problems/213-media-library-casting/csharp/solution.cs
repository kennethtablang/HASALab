public class MediaItem
{
    public string Title { get; }
    public MediaItem(string title) { Title = title; }
}

public class Book : MediaItem
{
    public int Pages { get; }
    public Book(string title, int pages) : base(title) { Pages = pages; }
}

public class Movie : MediaItem
{
    public int Minutes { get; }
    public Movie(string title, int minutes) : base(title) { Minutes = minutes; }
}

public class Song : MediaItem
{
    public int Seconds { get; }
    public string Artist { get; }
    public Song(string title, int seconds, string artist) : base(title) { Seconds = seconds; Artist = artist; }
}

public static class Library
{
    public static string Describe(MediaItem item)
    {
        if (item is Book b) return $"Book: {b.Title} ({b.Pages} pages)";
        if (item is Movie m) return $"Movie: {m.Title} ({m.Minutes} min)";
        if (item is Song s) return $"Song: {s.Title} by {s.Artist} ({s.Seconds / 60}:{s.Seconds % 60:D2})";
        return $"Item: {item.Title}";
    }

    public static int PagesOf(MediaItem item)
    {
        Book? book = item as Book;   // null when item is not a Book
        return book is null ? -1 : book.Pages;
    }

    public static int TotalPages(List<MediaItem> items)
    {
        int total = 0;
        foreach (var item in items)
            if (item is Book b) total += b.Pages;
        return total;
    }

    public static int TotalPlaySeconds(List<MediaItem> items)
    {
        int total = 0;
        foreach (var item in items)
        {
            if (item is Movie m) total += m.Minutes * 60;
            else if (item is Song s) total += s.Seconds;
        }
        return total;
    }

    public static int CountByArtist(List<MediaItem> items, string artist)
    {
        return items.Count(item => item is Song s && s.Artist == artist);
    }
}
