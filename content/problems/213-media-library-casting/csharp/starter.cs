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
        // TODO
        return "";
    }

    public static int PagesOf(MediaItem item)
    {
        // TODO
        return -1;
    }

    public static int TotalPages(List<MediaItem> items)
    {
        // TODO
        return 0;
    }

    public static int TotalPlaySeconds(List<MediaItem> items)
    {
        // TODO
        return 0;
    }

    public static int CountByArtist(List<MediaItem> items, string artist)
    {
        // TODO
        return 0;
    }
}
