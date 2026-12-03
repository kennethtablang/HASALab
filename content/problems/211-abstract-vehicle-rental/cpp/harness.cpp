#include <iostream>
#include <memory>
#include <string>
#include <type_traits>
#include <vector>

int main() {
    std::cout << "Vehicle is abstract: " << (std::is_abstract<Vehicle>::value ? "yes" : "no") << "\n";
    int n;
    std::cin >> n;
    std::vector<std::unique_ptr<Vehicle>> fleet;
    for (int i = 0; i < n; i++) {
        std::string line;
        std::cin >> line;
        std::vector<std::string> f;
        for (size_t start = 0;;) {
            size_t bar = line.find('|', start);
            f.push_back(line.substr(start, bar - start));
            if (bar == std::string::npos) break;
            start = bar + 1;
        }
        if (f[0] == "car") fleet.push_back(std::make_unique<Car>(f[1], std::stoi(f[2]), std::stoi(f[3])));
        else if (f[0] == "motorcycle") fleet.push_back(std::make_unique<Motorcycle>(f[1], std::stoi(f[2])));
        else fleet.push_back(std::make_unique<Truck>(f[1], std::stoi(f[2]), std::stoi(f[3])));
    }
    auto find = [&](const std::string& plate) -> Vehicle& {
        for (auto& v : fleet) if (v->getPlate() == plate) return *v;
        return *fleet[0];
    };
    int q;
    std::cin >> q;
    for (int i = 0; i < q; i++) {
        std::string cmd, plate;
        std::cin >> cmd;
        if (cmd == "quote") { int d; std::cin >> plate >> d; std::cout << find(plate).quote(d) << "\n"; }
        else if (cmd == "rent") { std::cin >> plate; std::cout << (find(plate).rent() ? "Rented " + plate : plate + " is not available") << "\n"; }
        else if (cmd == "return") { std::cin >> plate; std::cout << (find(plate).giveBack() ? "Returned " + plate : plate + " was not rented") << "\n"; }
        else if (cmd == "available") {
            std::string list;
            for (auto& v : fleet) if (v->isAvailable()) list += (list.empty() ? "" : ", ") + v->getPlate();
            std::cout << "Available: " << (list.empty() ? "none" : list) << "\n";
        } else if (cmd == "cheapest") {
            int d;
            std::cin >> d;
            const Vehicle* best = nullptr;
            for (auto& v : fleet)
                if (v->isAvailable() && (!best || v->rentalCost(d) < best->rentalCost(d))) best = v.get();
            std::cout << "Cheapest: " << (best ? best->quote(d) : "none") << "\n";
        }
    }
}
