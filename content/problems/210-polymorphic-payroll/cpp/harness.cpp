#include <iostream>
#include <memory>
#include <string>
#include <vector>

int main() {
    std::string line;
    std::getline(std::cin, line);
    int n = std::stoi(line);
    std::vector<std::unique_ptr<Employee>> staff;
    for (int i = 0; i < n; i++) {
        std::getline(std::cin, line);
        std::vector<std::string> f;
        for (size_t start = 0;;) {
            size_t bar = line.find('|', start);
            f.push_back(line.substr(start, bar - start));
            if (bar == std::string::npos) break;
            start = bar + 1;
        }
        if (f[0] == "salaried") staff.push_back(std::make_unique<SalariedEmployee>(f[1], std::stoi(f[2])));
        else if (f[0] == "hourly") staff.push_back(std::make_unique<HourlyEmployee>(f[1], std::stoi(f[2]), std::stoi(f[3])));
        else if (f[0] == "commission") staff.push_back(std::make_unique<CommissionEmployee>(f[1], std::stoi(f[2]), std::stoi(f[3]), std::stoi(f[4])));
        else staff.push_back(std::make_unique<Employee>(f[1]));
    }
    const Employee* best = staff[0].get();
    long long total = 0;
    for (const auto& e : staff) {
        std::cout << e->describe() << "\n";
        total += e->pay();
        if (e->pay() > best->pay()) best = e.get();
    }
    std::cout << "Total payroll: " << total << "\n";
    std::cout << "Highest paid: " << best->describe() << "\n";
}
