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

    int pay() const override { return monthlySalary; }
    string title() const override { return "Salaried"; }
};

class HourlyEmployee : public Employee {
    int hourlyRate;
    int hours;
public:
    HourlyEmployee(const string& name, int hourlyRate, int hours) : Employee(name), hourlyRate(hourlyRate), hours(hours) {}

    int pay() const override { return hourlyRate * hours + max(0, hours - 160) * hourlyRate / 2; }
    string title() const override { return "Hourly"; }
};

class CommissionEmployee : public Employee {
    int basePay;
    int sales;
    int percent;
public:
    CommissionEmployee(const string& name, int basePay, int sales, int percent)
        : Employee(name), basePay(basePay), sales(sales), percent(percent) {}

    int pay() const override { return basePay + (int)((long long)sales * percent / 100); }
    string title() const override { return "Commission"; }
};
