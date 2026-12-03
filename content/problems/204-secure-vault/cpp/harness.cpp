#include <iostream>
#include <string>

int main() {
    std::string pin, cmd;
    int balance, q;
    std::cin >> pin >> balance >> q;
    Vault vault(pin, balance);
    for (int i = 0; i < q; i++) {
        std::cin >> cmd;
        if (cmd == "deposit") { int a; std::cin >> a; std::cout << (vault.deposit(a) ? "OK" : "INVALID") << "\n"; }
        else if (cmd == "withdraw") { std::string p; int a; std::cin >> p >> a; std::cout << vault.withdraw(p, a) << "\n"; }
        else if (cmd == "balance") { std::string p; std::cin >> p; int b = vault.getBalance(p); if (b == -1) std::cout << "DENIED\n"; else std::cout << b << "\n"; }
        else if (cmd == "locked") std::cout << (vault.isLocked() ? "yes" : "no") << "\n";
    }
}
