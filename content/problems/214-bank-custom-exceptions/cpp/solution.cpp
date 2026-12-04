#include <map>
#include <stdexcept>
#include <string>
using namespace std;

class BankException : public runtime_error {
public:
    explicit BankException(const string& message) : runtime_error(message) {}
};

class InsufficientFundsException : public BankException {
    string accountId;
    int shortfall;
public:
    InsufficientFundsException(const string& accountId, int shortfall)
        : BankException("Insufficient funds in " + accountId), accountId(accountId), shortfall(shortfall) {}
    string getAccountId() const {
        return accountId;
    }
    int getShortfall() const {
        return shortfall;
    }
};

class AccountNotFoundException : public BankException {
    string accountId;
public:
    explicit AccountNotFoundException(const string& accountId)
        : BankException("No account " + accountId), accountId(accountId) {}
    string getAccountId() const {
        return accountId;
    }
};

class InvalidAmountException : public BankException {
    int amount;
public:
    explicit InvalidAmountException(int amount)
        : BankException("Invalid amount " + to_string(amount)), amount(amount) {}
    int getAmount() const {
        return amount;
    }
};

class Bank {
    map<string, int> accounts;

    int& find(const string& id) {
        auto it = accounts.find(id);
        if (it == accounts.end()) throw AccountNotFoundException(id);
        return it->second;
    }

public:
    void open(const string& id, int initial) {
        if (initial < 0) throw InvalidAmountException(initial);
        if (accounts.count(id)) throw BankException("Account " + id + " already exists");
        accounts[id] = initial;
    }

    void deposit(const string& id, int amount) {
        if (amount <= 0) throw InvalidAmountException(amount);
        find(id) += amount;
    }

    void withdraw(const string& id, int amount) {
        if (amount <= 0) throw InvalidAmountException(amount);
        int& balance = find(id);
        if (amount > balance) throw InsufficientFundsException(id, amount - balance);
        balance -= amount;
    }

    void transfer(const string& from, const string& to, int amount) {
        if (amount <= 0) throw InvalidAmountException(amount);
        int& source = find(from);
        int& target = find(to);
        if (from == to) throw BankException("Cannot transfer to the same account");
        if (amount > source) throw InsufficientFundsException(from, amount - source);
        source -= amount;
        target += amount;
    }

    int balance(const string& id) {
        return find(id);
    }

    int total() const {
        int sum = 0;
        for (const auto& [id, b] : accounts) sum += b;
        return sum;
    }
};
