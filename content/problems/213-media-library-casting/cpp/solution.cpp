#include <cstdio>
#include <string>
#include <vector>
using namespace std;

class MediaItem {
    string title;
public:
    MediaItem(const string& title) : title(title) {}
    virtual ~MediaItem() = default;   // a virtual function makes dynamic_cast possible
    string getTitle() const { return title; }
};

class Book : public MediaItem {
    int pages;
public:
    Book(const string& title, int pages) : MediaItem(title), pages(pages) {}
    int getPages() const { return pages; }
};

class Movie : public MediaItem {
    int minutes;
public:
    Movie(const string& title, int minutes) : MediaItem(title), minutes(minutes) {}
    int getMinutes() const { return minutes; }
};

class Song : public MediaItem {
    int seconds;
    string artist;
public:
    Song(const string& title, int seconds, const string& artist) : MediaItem(title), seconds(seconds), artist(artist) {}
    int getSeconds() const { return seconds; }
    string getArtist() const { return artist; }
};

class Library {
public:
    static string describe(const MediaItem* item) {
        if (auto b = dynamic_cast<const Book*>(item))
            return "Book: " + b->getTitle() + " (" + to_string(b->getPages()) + " pages)";
        if (auto m = dynamic_cast<const Movie*>(item))
            return "Movie: " + m->getTitle() + " (" + to_string(m->getMinutes()) + " min)";
        if (auto s = dynamic_cast<const Song*>(item)) {
            char time[16];
            snprintf(time, sizeof time, "%d:%02d", s->getSeconds() / 60, s->getSeconds() % 60);
            return "Song: " + s->getTitle() + " by " + s->getArtist() + " (" + time + ")";
        }
        return "Item: " + item->getTitle();
    }

    static int pagesOf(const MediaItem* item) {
        const Book* book = dynamic_cast<const Book*>(item);   // nullptr when item is not a Book
        return book ? book->getPages() : -1;
    }

    static int totalPages(const vector<MediaItem*>& items) {
        int total = 0;
        for (const MediaItem* item : items)
            if (auto b = dynamic_cast<const Book*>(item)) total += b->getPages();
        return total;
    }

    static int totalPlaySeconds(const vector<MediaItem*>& items) {
        int total = 0;
        for (const MediaItem* item : items) {
            if (auto m = dynamic_cast<const Movie*>(item)) total += m->getMinutes() * 60;
            else if (auto s = dynamic_cast<const Song*>(item)) total += s->getSeconds();
        }
        return total;
    }

    static int countByArtist(const vector<MediaItem*>& items, const string& artist) {
        int count = 0;
        for (const MediaItem* item : items)
            if (auto s = dynamic_cast<const Song*>(item); s && s->getArtist() == artist) count++;
        return count;
    }
};
