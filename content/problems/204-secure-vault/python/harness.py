def _hasa_main():
    import sys
    lines = sys.stdin.read().split("\n")
    pin, balance = lines[0].split()
    vault = Vault(pin, int(balance))
    for cmd in lines[2:2 + int(lines[1])]:
        p = cmd.split()
        if p[0] == "deposit":
            print("OK" if vault.deposit(int(p[1])) else "INVALID")
        elif p[0] == "withdraw":
            print(vault.withdraw(p[1], int(p[2])))
        elif p[0] == "balance":
            b = vault.get_balance(p[1])
            print("DENIED" if b == -1 else b)
        elif p[0] == "locked":
            print("yes" if vault.is_locked() else "no")

_hasa_main()
