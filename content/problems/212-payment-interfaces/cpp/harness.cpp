#include <iostream>
#include <memory>
#include <string>
#include <vector>

int main() {
    std::string line;
    std::getline(std::cin, line);
    int n = std::stoi(line);
    std::vector<std::shared_ptr<Payable>> payables;
    std::vector<std::shared_ptr<Discountable>> discountables;
    for (int i = 0; i < n; i++) {
        std::getline(std::cin, line);
        std::vector<std::string> f;
        for (size_t start = 0;;) {
            size_t bar = line.find('|', start);
            f.push_back(line.substr(start, bar - start));
            if (bar == std::string::npos) break;
            start = bar + 1;
        }
        if (f[0] == "invoice") {
            auto x = std::make_shared<Invoice>(f[1], std::stoi(f[2]), std::stoi(f[3]));
            payables.push_back(x);
            discountables.push_back(x);
        } else if (f[0] == "salary") {
            payables.push_back(std::make_shared<Salary>(f[1], std::stoi(f[2])));
        } else {
            auto x = std::make_shared<Subscription>(f[1], std::stoi(f[2]), std::stoi(f[3]));
            payables.push_back(x);
            discountables.push_back(x);
        }
    }
    int q;
    std::cin >> q;
    for (int i = 0; i < q; i++) {
        std::string cmd;
        std::cin >> cmd;
        if (cmd == "discount") {
            int pct, accepted = 0;
            std::cin >> pct;
            for (auto& d : discountables) if (d->applyDiscount(pct)) accepted++;
            std::cout << "Discount " << pct << "% accepted by " << accepted << " item(s)\n";
        } else if (cmd == "total") {
            long long total = 0;
            for (auto& x : payables) total += x->amountDue();
            std::cout << "Total due: " << total << "\n";
        } else if (cmd == "list") {
            for (auto& x : payables) std::cout << x->describe() << "\n";
        } else if (cmd == "largest") {
            auto best = payables[0];
            for (auto& x : payables) if (x->amountDue() > best->amountDue()) best = x;
            std::cout << "Largest: " << best->describe() << "\n";
        }
    }
}
