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

    // TODO: make kind() and rentalCost(days) pure virtual (= 0), which makes Vehicle abstract
    virtual string kind() const { return ""; }
    virtual int rentalCost(int days) const { return 0; }

    string quote(int days) const {
        // TODO
        return "";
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

    // TODO: override kind() and rentalCost(days)
};

class Motorcycle : public Vehicle {
public:
    Motorcycle(const string& plate, int dailyRate) : Vehicle(plate, dailyRate) {}

    // TODO: override kind() and rentalCost(days)
};

class Truck : public Vehicle {
    int tons;
public:
    Truck(const string& plate, int dailyRate, int tons) : Vehicle(plate, dailyRate), tons(tons) {}

    // TODO: override kind() and rentalCost(days)
};
