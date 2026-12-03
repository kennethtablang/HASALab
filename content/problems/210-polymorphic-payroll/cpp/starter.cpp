#include <algorithm>
#include <string>
using namespace std;

class Employee {
    string name;
public:
    Employee(const string& name) : name(name) {}
    virtual ~Employee() = default;

    string getName() const { return name; }
    virtual int pay() const { return 0; }
    virtual string title() const { return "Volunteer"; }
    string describe() const { return name + " (" + title() + "): " + to_string(pay()); }
};

class SalariedEmployee : public Employee {
    int monthlySalary;
public:
    SalariedEmployee(const string& name, int monthlySalary) : Employee(name), monthlySalary(monthlySalary) {}

    // TODO: override pay() and title()
};

class HourlyEmployee : public Employee {
    int hourlyRate;
    int hours;
public:
    HourlyEmployee(const string& name, int hourlyRate, int hours) : Employee(name), hourlyRate(hourlyRate), hours(hours) {}

    // TODO: override pay() and title()
};

class CommissionEmployee : public Employee {
    int basePay;
    int sales;
    int percent;
public:
    CommissionEmployee(const string& name, int basePay, int sales, int percent)
        : Employee(name), basePay(basePay), sales(sales), percent(percent) {}

    // TODO: override pay() and title()
};
