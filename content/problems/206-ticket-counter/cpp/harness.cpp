#include <iostream>
#include <string>
#include <vector>

int main() {
    std::string line;
    std::getline(std::cin, line);
    int q = std::stoi(line);
    std::vector<Ticket> tickets;
    for (int i = 0; i < q; i++) {
        std::getline(std::cin, line);
        size_t space = line.find(' ');
        std::string word = line.substr(0, space);
        std::string rest = space == std::string::npos ? "" : line.substr(space + 1);
        if (word == "new") {
            tickets.push_back(Ticket(rest));
            std::cout << "Ticket #" << tickets.back().getNumber() << " issued to " << rest << "\n";
        } else if (word == "count") {
            std::cout << "Issued: " << Ticket::issuedCount() << "\n";
        } else if (word == "reset") {
            Ticket::resetCounter();
            std::cout << "Counter reset\n";
        } else if (word == "info") {
            const Ticket& t = tickets[std::stoi(rest) - 1];
            std::cout << "Ticket #" << t.getNumber() << " belongs to " << t.getHolder() << "\n";
        }
    }
}
