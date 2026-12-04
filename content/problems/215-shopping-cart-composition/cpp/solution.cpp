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
        quantity += n;
    }

    int subtotal() const {
        return product->getPrice() * quantity;
    }
};

class Cart {
    vector<CartItem> items;
    const Coupon* coupon = nullptr;
public:
    void add(const Product* product, int qty) {
        for (CartItem& item : items)
            if (item.getProduct()->getCode() == product->getCode()) { item.addQuantity(qty); return; }
        items.emplace_back(product, qty);
    }

    int remove(const string& code, int qty) {
        for (size_t i = 0; i < items.size(); i++) {
            if (items[i].getProduct()->getCode() != code) continue;
            int removed = min(qty, items[i].getQuantity());
            items[i].addQuantity(-removed);
            if (items[i].getQuantity() == 0) items.erase(items.begin() + i);
            return removed;
        }
        return 0;
    }

    bool applyCoupon(const Coupon* c) {
        if (subtotal() < c->getMinTotal()) return false;
        coupon = c;
        return true;
    }

    int subtotal() const {
        int sum = 0;
        for (const CartItem& item : items) sum += item.subtotal();
        return sum;
    }

    int discount() const {
        if (!coupon || subtotal() < coupon->getMinTotal()) return 0;
        return subtotal() * coupon->getPercent() / 100;
    }

    int total() const {
        return subtotal() - discount();
    }

    int itemCount() const {
        int count = 0;
        for (const CartItem& item : items) count += item.getQuantity();
        return count;
    }

    string receipt() const {
        if (items.empty()) return "Cart is empty";
        string r;
        for (const CartItem& i : items)
            r += to_string(i.getQuantity()) + " x " + i.getProduct()->getName() + " @ " + to_string(i.getProduct()->getPrice())
               + " = " + to_string(i.subtotal()) + "\n";
        r += "Subtotal: " + to_string(subtotal()) + "\n";
        if (discount() > 0) r += "Coupon " + coupon->getCode() + ": -" + to_string(discount()) + "\n";
        r += "Total: " + to_string(total());
        return r;
    }
};
