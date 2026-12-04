#include <deque>
#include <iostream>
#include <map>
#include <sstream>
#include <string>

int main() {
    std::deque<Product> catalog;
    std::deque<Coupon> couponList;
    std::map<std::string, const Product*> products;
    std::map<std::string, const Coupon*> coupons;
    std::string line;
    auto split = [](const std::string& s) {
        std::vector<std::string> f;
        for (size_t start = 0;;) {
            size_t bar = s.find('|', start);
            f.push_back(s.substr(start, bar - start));
            if (bar == std::string::npos) break;
            start = bar + 1;
        }
        return f;
    };
    std::getline(std::cin, line);
    int p = std::stoi(line);
    for (int i = 0; i < p; i++) {
        std::getline(std::cin, line);
        auto f = split(line);
        catalog.emplace_back(f[0], f[1], std::stoi(f[2]));
        products[f[0]] = &catalog.back();
    }
    std::getline(std::cin, line);
    int c = std::stoi(line);
    for (int i = 0; i < c; i++) {
        std::getline(std::cin, line);
        auto f = split(line);
        couponList.emplace_back(f[0], std::stoi(f[1]), std::stoi(f[2]));
        coupons[f[0]] = &couponList.back();
    }
    Cart cart;
    std::getline(std::cin, line);
    int q = std::stoi(line);
    for (int i = 0; i < q; i++) {
        std::getline(std::cin, line);
        std::istringstream ss(line);
        std::string cmd, code;
        int n = 0;
        ss >> cmd >> code >> n;
        if (cmd == "add") { cart.add(products[code], n); std::cout << "Added " << n << " x " << products[code]->getName() << "\n"; }
        else if (cmd == "remove") {
            int removed = cart.remove(code, n);
            if (removed > 0) std::cout << "Removed " << removed << " x " << products[code]->getName() << "\n";
            else std::cout << code << " is not in the cart\n";
        } else if (cmd == "coupon") {
            const Coupon* coupon = coupons[code];
            if (cart.applyCoupon(coupon)) std::cout << "Coupon " << coupon->getCode() << " applied\n";
            else std::cout << "Coupon " << coupon->getCode() << " needs at least " << coupon->getMinTotal() << "\n";
        } else if (cmd == "count") std::cout << "Items: " << cart.itemCount() << "\n";
        else if (cmd == "receipt") std::cout << cart.receipt() << "\n";
    }
}
