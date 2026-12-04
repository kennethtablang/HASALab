class MediaItem:
    def __init__(self, title):
        self.title = title


class Book(MediaItem):
    def __init__(self, title, pages):
        super().__init__(title)
        self.pages = pages


class Movie(MediaItem):
    def __init__(self, title, minutes):
        super().__init__(title)
        self.minutes = minutes


class Song(MediaItem):
    def __init__(self, title, seconds, artist):
        super().__init__(title)
        self.seconds = seconds
        self.artist = artist


class Library:
    @staticmethod
    def describe(item):
        if isinstance(item, Book):
            return f"Book: {item.title} ({item.pages} pages)"
        if isinstance(item, Movie):
            return f"Movie: {item.title} ({item.minutes} min)"
        if isinstance(item, Song):
            return f"Song: {item.title} by {item.artist} ({item.seconds // 60}:{item.seconds % 60:02d})"
        return f"Item: {item.title}"

    @staticmethod
    def pages_of(item):
        return item.pages if isinstance(item, Book) else -1

    @staticmethod
    def total_pages(items):
        return sum(item.pages for item in items if isinstance(item, Book))

    @staticmethod
    def total_play_seconds(items):
        total = 0
        for item in items:
            if isinstance(item, Movie):
                total += item.minutes * 60
            elif isinstance(item, Song):
                total += item.seconds
        return total

    @staticmethod
    def count_by_artist(items, artist):
        return sum(1 for item in items if isinstance(item, Song) and item.artist == artist)
