class MediaItem {
    constructor(title) { this.title = title; }
}

class Book extends MediaItem {
    constructor(title, pages) { super(title); this.pages = pages; }
}

class Movie extends MediaItem {
    constructor(title, minutes) { super(title); this.minutes = minutes; }
}

class Song extends MediaItem {
    constructor(title, seconds, artist) { super(title); this.seconds = seconds; this.artist = artist; }
}

class Library {
    static describe(item) {
        // TODO
        return "";
    }

    static pagesOf(item) {
        // TODO
        return -1;
    }

    static totalPages(items) {
        // TODO
        return 0;
    }

    static totalPlaySeconds(items) {
        // TODO
        return 0;
    }

    static countByArtist(items, artist) {
        // TODO
        return 0;
    }
}
