#include <string>
using namespace std;

class Vault {
    string pin;
    int balance;
    int failed = 0;
    bool locked = false;

    bool checkPin(const string& attempt) {
        if (locked) return false;
        if (attempt == pin) {
            failed = 0;
            return true;
        }
        failed++;
        if (failed >= MAX_ATTEMPTS) locked = true;
        return false;
    }

public:
    static const int MAX_ATTEMPTS = 3;

    Vault(const string& pin, int balance) {
        this->pin = pin;
        this->balance = balance;
    }

    bool deposit(int amount) {
        if (amount <= 0) return false;
        balance += amount;
        return true;
    }

    string withdraw(const string& attempt, int amount) {
        if (locked) return "LOCKED";
        if (!checkPin(attempt)) return "WRONG PIN";
        if (amount <= 0) return "INVALID";
        if (amount > balance) return "INSUFFICIENT";
        balance -= amount;
        return "OK";
    }

    int getBalance(const string& attempt) {
        return checkPin(attempt) ? balance : -1;
    }

    bool isLocked() const {
        return locked;
    }
};
