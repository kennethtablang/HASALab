#include <string>
using namespace std;

class Vault {
    // TODO: private fields: pin, balance, failed attempts, locked

    bool checkPin(const string& attempt) {
        // TODO
        return false;
    }

public:
    static const int MAX_ATTEMPTS = 3;

    Vault(const string& pin, int balance) {
        // TODO
    }

    bool deposit(int amount) {
        // TODO
        return false;
    }

    string withdraw(const string& attempt, int amount) {
        // TODO
        return "";
    }

    int getBalance(const string& attempt) {
        // TODO
        return -1;
    }

    bool isLocked() const {
        // TODO
        return false;
    }
};
