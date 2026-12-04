def _hasa_main():
    import sys
    lines = sys.stdin.read().split("\n")
    bank = Bank()
    for cmd in lines[1:1 + int(lines[0])]:
        p = cmd.split()
        try:
            if p[0] == "open":
                bank.open(p[1], int(p[2]))
                print(f"Opened {p[1]} with {p[2]}")
            elif p[0] == "deposit":
                bank.deposit(p[1], int(p[2]))
                print(f"{p[1]}: {bank.balance(p[1])}")
            elif p[0] == "withdraw":
                bank.withdraw(p[1], int(p[2]))
                print(f"{p[1]}: {bank.balance(p[1])}")
            elif p[0] == "transfer":
                bank.transfer(p[1], p[2], int(p[3]))
                print(f"{p[1]}: {bank.balance(p[1])}, {p[2]}: {bank.balance(p[2])}")
            elif p[0] == "balance":
                print(f"{p[1]}: {bank.balance(p[1])}")
        except InsufficientFundsError as e:
            print(f"Error: insufficient funds in {e.account_id} (short by {e.shortfall})")
        except AccountNotFoundError as e:
            print(f"Error: no account {e.account_id}")
        except InvalidAmountError as e:
            print(f"Error: invalid amount {e.amount}")
        except BankError as e:
            print(f"Error: {e}")
    print(f"Total in bank: {bank.total()}")

_hasa_main()
