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
        // TODO
        return "";
    }

    static int pagesOf(const MediaItem* item) {
        // TODO
        return -1;
    }

    static int totalPages(const vector<MediaItem*>& items) {
        // TODO
        return 0;
    }

    static int totalPlaySeconds(const vector<MediaItem*>& items) {
        // TODO
        return 0;
    }

    static int countByArtist(const vector<MediaItem*>& items, const string& artist) {
        // TODO
        return 0;
    }
};
