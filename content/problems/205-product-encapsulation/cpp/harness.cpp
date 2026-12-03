#include <iostream>
#include <string>

int main() {
    std::string line;
    std::getline(std::cin, line);
    size_t a = line.find('|'), b = line.find('|', a + 1);
    Product p(line.substr(0, a), std::stoi(line.substr(a + 1, b - a - 1)), std::stoi(line.substr(b + 1)));
    int q;
    std::cin >> q;
    for (int i = 0; i < q; i++) {
        std::string cmd;
        std::cin >> cmd;
        if (cmd == "show") { std::cout << p.getName() << ": price " << p.getPrice() << ", stock " << p.getStock() << "\n"; continue; }
        int v;
        std::cin >> v;
        if (cmd == "price") p.setPrice(v);
        else if (cmd == "stock") p.setStock(v);
        else if (cmd == "discount") p.applyDiscount(v);
        else if (cmd == "sell") std::cout << (p.sell(v) ? "Sold " : "Cannot sell ") << v << "\n";
    }
}
