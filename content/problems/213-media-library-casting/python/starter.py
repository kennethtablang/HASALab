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
        # TODO
        return ""

    @staticmethod
    def pages_of(item):
        # TODO
        return -1

    @staticmethod
    def total_pages(items):
        # TODO
        return 0

    @staticmethod
    def total_play_seconds(items):
        # TODO
        return 0

    @staticmethod
    def count_by_artist(items, artist):
        # TODO
        return 0
