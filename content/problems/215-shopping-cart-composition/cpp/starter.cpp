#include <algorithm>
#include <string>
#include <vector>
using namespace std;

class Product {
    string code, name;
    int price;
public:
    Product(const string& code, const string& name, int price) : code(code), name(name), price(price) {}
    string getCode() const { return code; }
    string getName() const { return name; }
    int getPrice() const { return price; }
};

class Coupon {
    string code;
    int percent, minTotal;
public:
    Coupon(const string& code, int percent, int minTotal) : code(code), percent(percent), minTotal(minTotal) {}
    string getCode() const { return code; }
    int getPercent() const { return percent; }
    int getMinTotal() const { return minTotal; }
};

class CartItem {
    const Product* product;   // aggregation: the product lives in the catalog, not in the item
    int quantity;
public:
    CartItem(const Product* product, int quantity) : product(product), quantity(quantity) {}

    const Product* getProduct() const { return product; }
    int getQuantity() const { return quantity; }

    void addQuantity(int n) {
        // TODO
    }

    int subtotal() const {
        // TODO
        return 0;
    }
};

class Cart {
    // TODO: composition: the cart owns its CartItems (a vector of objects); aggregation: it points to a Coupon
public:
    void add(const Product* product, int qty) {
        // TODO
    }

    int remove(const string& code, int qty) {
        // TODO
        return 0;
    }

    bool applyCoupon(const Coupon* c) {
        // TODO
        return false;
    }

    int subtotal() const {
        // TODO
        return 0;
    }

    int discount() const {
        // TODO
        return 0;
    }

    int total() const {
        // TODO
        return 0;
    }

    int itemCount() const {
        // TODO
        return 0;
    }

    string receipt() const {
        // TODO
        return "";
    }
};
