#include <iostream>
#include <memory>
#include <string>
#include <vector>

int main() {
    std::string line;
    std::getline(std::cin, line);
    int n = std::stoi(line);
    std::vector<std::unique_ptr<MediaItem>> owned;
    std::vector<MediaItem*> items;
    for (int i = 0; i < n; i++) {
        std::getline(std::cin, line);
        std::vector<std::string> f;
        for (size_t start = 0;;) {
            size_t bar = line.find('|', start);
            f.push_back(line.substr(start, bar - start));
            if (bar == std::string::npos) break;
            start = bar + 1;
        }
        if (f[0] == "book") owned.push_back(std::make_unique<Book>(f[1], std::stoi(f[2])));
        else if (f[0] == "movie") owned.push_back(std::make_unique<Movie>(f[1], std::stoi(f[2])));
        else if (f[0] == "song") owned.push_back(std::make_unique<Song>(f[1], std::stoi(f[2]), f[3]));
        else owned.push_back(std::make_unique<MediaItem>(f[1]));
        items.push_back(owned.back().get());
    }
    std::getline(std::cin, line);
    int q = std::stoi(line);
    for (int i = 0; i < q; i++) {
        std::getline(std::cin, line);
        size_t sp = line.find(' ');
        std::string word = line.substr(0, sp);
        std::string rest = sp == std::string::npos ? "" : line.substr(sp + 1);
        if (word == "describe") std::cout << Library::describe(items[std::stoi(rest) - 1]) << "\n";
        else if (word == "pages") {
            int pages = Library::pagesOf(items[std::stoi(rest) - 1]);
            if (pages == -1) std::cout << "not a book\n"; else std::cout << pages << "\n";
        } else if (word == "totals") {
            int s = Library::totalPlaySeconds(items);
            std::cout << "Pages: " << Library::totalPages(items) << " | Play time: " << s / 60 << " min " << s % 60 << " s\n";
        } else if (word == "artist") {
            std::cout << Library::countByArtist(items, rest) << " song(s) by " << rest << "\n";
        }
    }
}
