#include <iostream>
#include <sstream>
#include <string>

int main() {
    Bank bank;
    std::string line;
    std::getline(std::cin, line);
    int q = std::stoi(line);
    for (int i = 0; i < q; i++) {
        std::getline(std::cin, line);
        std::istringstream ss(line);
        std::string cmd, a, b;
        int amount = 0;
        ss >> cmd;
        try {
            if (cmd == "open") { ss >> a >> amount; bank.open(a, amount); std::cout << "Opened " << a << " with " << amount << "\n"; }
            else if (cmd == "deposit") { ss >> a >> amount; bank.deposit(a, amount); std::cout << a << ": " << bank.balance(a) << "\n"; }
            else if (cmd == "withdraw") { ss >> a >> amount; bank.withdraw(a, amount); std::cout << a << ": " << bank.balance(a) << "\n"; }
            else if (cmd == "transfer") {
                ss >> a >> b >> amount;
                bank.transfer(a, b, amount);
                std::cout << a << ": " << bank.balance(a) << ", " << b << ": " << bank.balance(b) << "\n";
            }
            else if (cmd == "balance") { ss >> a; int balance = bank.balance(a); std::cout << a << ": " << balance << "\n"; }
        } catch (const InsufficientFundsException& e) {
            std::cout << "Error: insufficient funds in " << e.getAccountId() << " (short by " << e.getShortfall() << ")\n";
        } catch (const AccountNotFoundException& e) {
            std::cout << "Error: no account " << e.getAccountId() << "\n";
        } catch (const InvalidAmountException& e) {
            std::cout << "Error: invalid amount " << e.getAmount() << "\n";
        } catch (const BankException& e) {
            std::cout << "Error: " << e.what() << "\n";
        }
    }
    std::cout << "Total in bank: " << bank.total() << "\n";
}
