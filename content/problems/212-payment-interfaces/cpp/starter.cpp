#include <string>
using namespace std;

// C++ has no "interface" keyword: an interface is a class with only pure virtual functions.
class Payable {
public:
    virtual ~Payable() = default;
    virtual int amountDue() const = 0;
    virtual string describe() const = 0;
};

class Discountable {
public:
    virtual ~Discountable() = default;
    virtual bool applyDiscount(int percent) = 0;
};

class Invoice : public Payable, public Discountable {
    // TODO: fields, and the constructor body
public:
    Invoice(const string& id, int quantity, int unitPrice) {
        // TODO
    }

    int amountDue() const override {
        // TODO
        return 0;
    }

    string describe() const override {
        // TODO
        return "";
    }

    bool applyDiscount(int percent) override {
        // TODO
        return false;
    }
};

class Salary : public Payable {
    // TODO: fields, and the constructor body
public:
    Salary(const string& employee, int monthly) {
        // TODO
    }

    int amountDue() const override {
        // TODO
        return 0;
    }

    string describe() const override {
        // TODO
        return "";
    }
};

class Subscription : public Payable, public Discountable {
    // TODO: fields, and the constructor body
public:
    Subscription(const string& service, int monthlyFee, int months) {
        // TODO
    }

    int amountDue() const override {
        // TODO
        return 0;
    }

    string describe() const override {
        // TODO
        return "";
    }

    bool applyDiscount(int percent) override {
        // TODO
        return false;
    }
};
