import java.util.List;

class MediaItem {
    private final String title;
    public MediaItem(String title) { this.title = title; }
    public String getTitle() { return title; }
}

class Book extends MediaItem {
    private final int pages;
    public Book(String title, int pages) { super(title); this.pages = pages; }
    public int getPages() { return pages; }
}

class Movie extends MediaItem {
    private final int minutes;
    public Movie(String title, int minutes) { super(title); this.minutes = minutes; }
    public int getMinutes() { return minutes; }
}

class Song extends MediaItem {
    private final int seconds;
    private final String artist;
    public Song(String title, int seconds, String artist) { super(title); this.seconds = seconds; this.artist = artist; }
    public int getSeconds() { return seconds; }
    public String getArtist() { return artist; }
}

public class Library {
    public static String describe(MediaItem item) {
        if (item instanceof Book b) return "Book: " + b.getTitle() + " (" + b.getPages() + " pages)";
        if (item instanceof Movie m) return "Movie: " + m.getTitle() + " (" + m.getMinutes() + " min)";
        if (item instanceof Song s)
            return "Song: " + s.getTitle() + " by " + s.getArtist() + " (" + s.getSeconds() / 60 + ":" + String.format("%02d", s.getSeconds() % 60) + ")";
        return "Item: " + item.getTitle();
    }

    public static int pagesOf(MediaItem item) {
        if (!(item instanceof Book)) return -1;
        Book book = (Book) item;   // safe: checked first
        return book.getPages();
    }

    public static int totalPages(List<MediaItem> items) {
        int total = 0;
        for (MediaItem item : items)
            if (item instanceof Book b) total += b.getPages();
        return total;
    }

    public static int totalPlaySeconds(List<MediaItem> items) {
        int total = 0;
        for (MediaItem item : items) {
            if (item instanceof Movie m) total += m.getMinutes() * 60;
            else if (item instanceof Song s) total += s.getSeconds();
        }
        return total;
    }

    public static int countByArtist(List<MediaItem> items, String artist) {
        int count = 0;
        for (MediaItem item : items)
            if (item instanceof Song s && s.getArtist().equals(artist)) count++;
        return count;
    }
}
