#include <map>
#include <stdexcept>
#include <string>
using namespace std;

class BankException : public runtime_error {
public:
    explicit BankException(const string& message) : runtime_error(message) {}
};

class InsufficientFundsException : public BankException {
    // TODO: fields for the account ID and the shortfall
public:
    InsufficientFundsException(const string& accountId, int shortfall)
        // TODO: initialize the base class and the fields
        : BankException("insufficient funds") {}
    string getAccountId() const {
        // TODO
        return "";
    }
    int getShortfall() const {
        // TODO
        return 0;
    }
};

class AccountNotFoundException : public BankException {
    // TODO
public:
    explicit AccountNotFoundException(const string& accountId)
        // TODO
        : BankException("account not found") {}
    string getAccountId() const {
        // TODO
        return "";
    }
};

class InvalidAmountException : public BankException {
    // TODO
public:
    explicit InvalidAmountException(int amount)
        // TODO
        : BankException("invalid amount") {}
    int getAmount() const {
        // TODO
        return 0;
    }
};

class Bank {
    map<string, int> accounts;

    int& find(const string& id) {
        // TODO: throw AccountNotFoundException if the account doesn't exist
        static int none = 0;
        return none;
    }

public:
    void open(const string& id, int initial) {
        // TODO
    }

    void deposit(const string& id, int amount) {
        // TODO
    }

    void withdraw(const string& id, int amount) {
        // TODO
    }

    void transfer(const string& from, const string& to, int amount) {
        // TODO
    }

    int balance(const string& id) {
        // TODO
        return 0;
    }

    int total() const {
        // TODO
        return 0;
    }
};
