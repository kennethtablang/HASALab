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
        if (item instanceof Book) return `Book: ${item.title} (${item.pages} pages)`;
        if (item instanceof Movie) return `Movie: ${item.title} (${item.minutes} min)`;
        if (item instanceof Song)
            return `Song: ${item.title} by ${item.artist} (${Math.floor(item.seconds / 60)}:${String(item.seconds % 60).padStart(2, '0')})`;
        return `Item: ${item.title}`;
    }

    static pagesOf(item) {
        return item instanceof Book ? item.pages : -1;
    }

    static totalPages(items) {
        return items.filter(item => item instanceof Book).reduce((sum, b) => sum + b.pages, 0);
    }

    static totalPlaySeconds(items) {
        let total = 0;
        for (const item of items) {
            if (item instanceof Movie) total += item.minutes * 60;
            else if (item instanceof Song) total += item.seconds;
        }
        return total;
    }

    static countByArtist(items, artist) {
        return items.filter(item => item instanceof Song && item.artist === artist).length;
    }
}
