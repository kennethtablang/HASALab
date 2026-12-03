#include <iostream>
#include <sstream>
#include <string>
#include <vector>

int main() {
    std::string line;
    std::getline(std::cin, line);
    int q = std::stoi(line);
    Clock clock;
    for (int i = 0; i < q; i++) {
        std::getline(std::cin, line);
        std::istringstream ss(line);
        std::string cmd;
        ss >> cmd;
        std::vector<int> a;
        for (int x; ss >> x;) a.push_back(x);
        if (cmd == "tick") clock.tick(a[0]);
        else if (a.empty()) clock = Clock();
        else if (a.size() == 2) clock = Clock(a[0], a[1]);
        else clock = Clock(a[0], a[1], a[2]);
        std::cout << clock.format() << "\n";
    }
}
