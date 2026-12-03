#include <string>
using namespace std;

class Book {
    string title;
    string author;
    int year;
public:
    Book(string title, string author, int year) {
        this->title = title;
        this->author = author;
        this->year = year;
    }

    string describe() const {
        return title + " by " + author + " (" + to_string(year) + ")";
    }

    bool isClassic(int currentYear) const {
        return currentYear - year >= 50;
    }
};
