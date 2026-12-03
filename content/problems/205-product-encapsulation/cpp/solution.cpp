#include <string>
using namespace std;

class Product {
    string name;
    int price = 0;
    int stock = 0;
public:
    Product(const string& name, int price, int stock) {
        size_t first = name.find_first_not_of(' ');
        size_t last = name.find_last_not_of(' ');
        this->name = first == string::npos ? "Unnamed" : name.substr(first, last - first + 1);
        setPrice(price);
        setStock(stock);
    }

    string getName() const { return name; }
    int getPrice() const { return price; }
    int getStock() const { return stock; }

    void setPrice(int value) {
        if (value >= 0) price = value;
    }

    void setStock(int value) {
        if (value >= 0) stock = value;
    }

    void applyDiscount(int percent) {
        if (percent >= 1 && percent <= 90) price = price * (100 - percent) / 100;
    }

    bool sell(int qty) {
        if (qty <= 0 || qty > stock) return false;
        stock -= qty;
        return true;
    }
};
