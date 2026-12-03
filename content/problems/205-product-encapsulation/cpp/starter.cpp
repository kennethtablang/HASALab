#include <string>
using namespace std;

class Product {
    string name;
    int price = 0;
    int stock = 0;
public:
    Product(const string& name, int price, int stock) {
        // TODO: trim the name (blank becomes "Unnamed"); use setPrice and setStock
        this->name = name;
    }

    string getName() const { return name; }
    int getPrice() const { return price; }
    int getStock() const { return stock; }

    void setPrice(int value) {
        // TODO: ignore negative values
    }

    void setStock(int value) {
        // TODO: ignore negative values
    }

    void applyDiscount(int percent) {
        // TODO
    }

    bool sell(int qty) {
        // TODO
        return false;
    }
};
