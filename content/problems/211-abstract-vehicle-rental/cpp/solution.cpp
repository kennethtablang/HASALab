#include <string>
using namespace std;

class Vehicle {
    string plate;
    int dailyRate;
    bool available = true;
public:
    Vehicle(const string& plate, int dailyRate) : plate(plate), dailyRate(dailyRate) {}
    virtual ~Vehicle() = default;

    string getPlate() const { return plate; }
    int getDailyRate() const { return dailyRate; }
    bool isAvailable() const { return available; }

    virtual string kind() const = 0;
    virtual int rentalCost(int days) const = 0;

    string quote(int days) const {
        return kind() + " " + plate + ": " + to_string(days) + " day(s) = " + to_string(rentalCost(days));
    }

    bool rent() {
        if (!available) return false;
        available = false;
        return true;
    }

    bool giveBack() {
        if (available) return false;
        available = true;
        return true;
    }
};

class Car : public Vehicle {
    int seats;
public:
    Car(const string& plate, int dailyRate, int seats) : Vehicle(plate, dailyRate), seats(seats) {}

    string kind() const override { return "Car"; }

    int rentalCost(int days) const override {
        int cost = getDailyRate() * days;
        return days >= 7 ? cost * 90 / 100 : cost;
    }
};

class Motorcycle : public Vehicle {
public:
    Motorcycle(const string& plate, int dailyRate) : Vehicle(plate, dailyRate) {}

    string kind() const override { return "Motorcycle"; }
    int rentalCost(int days) const override { return getDailyRate() * days + 50; }
};

class Truck : public Vehicle {
    int tons;
public:
    Truck(const string& plate, int dailyRate, int tons) : Vehicle(plate, dailyRate), tons(tons) {}

    string kind() const override { return "Truck"; }
    int rentalCost(int days) const override { return getDailyRate() * days + 100 * tons; }
};
