def _hasa_main():
    import sys
    lines = sys.stdin.read().split("\n")
    tickets = []
    for cmd in lines[1:1 + int(lines[0])]:
        word, _, rest = cmd.partition(" ")
        if word == "new":
            t = Ticket(rest)
            tickets.append(t)
            print(f"Ticket #{t.number} issued to {rest}")
        elif word == "count":
            print(f"Issued: {Ticket.issued_count()}")
        elif word == "reset":
            Ticket.reset_counter()
            print("Counter reset")
        elif word == "info":
            t = tickets[int(rest) - 1]
            print(f"Ticket #{t.number} belongs to {t.holder}")

_hasa_main()
