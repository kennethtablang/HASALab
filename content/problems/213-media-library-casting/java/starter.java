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
        // TODO
        return "";
    }

    public static int pagesOf(MediaItem item) {
        // TODO
        return -1;
    }

    public static int totalPages(List<MediaItem> items) {
        // TODO
        return 0;
    }

    public static int totalPlaySeconds(List<MediaItem> items) {
        // TODO
        return 0;
    }

    public static int countByArtist(List<MediaItem> items, String artist) {
        // TODO
        return 0;
    }
}
