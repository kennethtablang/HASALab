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
    string id;
    int quantity = 0;
    int unitPrice = 0;
    int discount = 0;
public:
    Invoice(const string& id, int quantity, int unitPrice) {
        this->id = id;
        this->quantity = quantity;
        this->unitPrice = unitPrice;
    }

    int amountDue() const override {
        return quantity * unitPrice * (100 - discount) / 100;
    }

    string describe() const override {
        return "Invoice " + id + ": " + to_string(amountDue());
    }

    bool applyDiscount(int percent) override {
        if (percent < 1 || percent > 50) return false;
        discount = percent;
        return true;
    }
};

class Salary : public Payable {
    string employee;
    int monthly = 0;
public:
    Salary(const string& employee, int monthly) {
        this->employee = employee;
        this->monthly = monthly;
    }

    int amountDue() const override {
        return monthly - monthly * 12 / 100;
    }

    string describe() const override {
        return "Salary for " + employee + ": " + to_string(amountDue());
    }
};

class Subscription : public Payable, public Discountable {
    string service;
    int monthlyFee = 0;
    int months = 0;
    int discount = 0;
public:
    Subscription(const string& service, int monthlyFee, int months) {
        this->service = service;
        this->monthlyFee = monthlyFee;
        this->months = months;
    }

    int amountDue() const override {
        return monthlyFee * months * (100 - discount) / 100;
    }

    string describe() const override {
        return "Subscription " + service + " x" + to_string(months) + ": " + to_string(amountDue());
    }

    bool applyDiscount(int percent) override {
        if (percent < 1 || percent > 50) return false;
        discount = percent;
        return true;
    }
};
