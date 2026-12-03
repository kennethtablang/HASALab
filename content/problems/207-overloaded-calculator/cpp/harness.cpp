#include <iostream>
#include <sstream>
#include <string>
#include <vector>

int main() {
    Calculator calc;
    std::string line;
    std::getline(std::cin, line);
    int q = std::stoi(line);
    for (int i = 0; i < q; i++) {
        std::getline(std::cin, line);
        std::istringstream ss(line);
        std::string cmd;
        ss >> cmd;
        if (cmd == "add") {
            std::vector<int> a;
            for (int x; ss >> x;) a.push_back(x);
            if (a.size() == 2) std::cout << calc.add(a[0], a[1]) << "\n";
            else std::cout << calc.add(a[0], a[1], a[2]) << "\n";
        } else if (cmd == "join") {
            std::string s, t;
            ss >> s >> t;
            std::cout << calc.add(s, t) << "\n";
        } else {
            std::string kind;
            if (cmd == "describe") ss >> kind;
            if (kind == "int") { int x; ss >> x; std::cout << calc.describe(x) << "\n"; }
            else if (kind == "text") std::cout << calc.describe(line.substr(std::string("describe text ").size())) << "\n";
            else {
                int n;
                ss >> n;
                std::vector<int> v(n);
                for (int& x : v) ss >> x;
                if (cmd == "sum") std::cout << calc.add(v) << "\n";
                else std::cout << calc.describe(v) << "\n";
            }
        }
    }
}
