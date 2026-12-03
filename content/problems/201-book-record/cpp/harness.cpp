#include <iostream>
#include <string>

int main() {
    std::string line;
    std::getline(std::cin, line);
    int current = std::stoi(line);
    std::getline(std::cin, line);
    int n = std::stoi(line);
    for (int i = 0; i < n; i++) {
        std::getline(std::cin, line);
        size_t a = line.find('|'), b = line.find('|', a + 1);
        Book book(line.substr(0, a), line.substr(a + 1, b - a - 1), std::stoi(line.substr(b + 1)));
        std::cout << book.describe() << (book.isClassic(current) ? " [classic]" : "") << "\n";
    }
}
