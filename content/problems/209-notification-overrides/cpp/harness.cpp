#include <iostream>
#include <memory>
#include <string>
#include <vector>

int main() {
    std::string line;
    std::getline(std::cin, line);
    int n = std::stoi(line);
    std::vector<std::unique_ptr<Notification>> items;
    for (int i = 0; i < n; i++) {
        std::getline(std::cin, line);
        size_t a = line.find('|'), b = line.find('|', a + 1);
        std::string kind = line.substr(0, a), to = line.substr(a + 1, b - a - 1), msg = line.substr(b + 1);
        if (kind == "email") items.push_back(std::make_unique<EmailNotification>(to, msg));
        else if (kind == "sms") items.push_back(std::make_unique<SmsNotification>(to, msg));
        else if (kind == "urgent") items.push_back(std::make_unique<UrgentSms>(to, msg));
        else items.push_back(std::make_unique<Notification>(to, msg));
    }
    int total = 0;
    for (const auto& item : items) {
        std::cout << item->send() << " (cost " << item->cost() << ")\n";
        total += item->cost();
    }
    std::cout << "Total cost: " << total << "\n";
}
