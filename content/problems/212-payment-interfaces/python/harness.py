def _hasa_main():
    import sys
    lines = sys.stdin.read().split("\n")
    n = int(lines[0])
    items = []
    for line in lines[1:1 + n]:
        f = line.split("|")
        if f[0] == "invoice":
            items.append(Invoice(f[1], int(f[2]), int(f[3])))
        elif f[0] == "salary":
            items.append(Salary(f[1], int(f[2])))
        else:
            items.append(Subscription(f[1], int(f[2]), int(f[3])))
    payables = [x for x in items if isinstance(x, Payable)]
    discountables = [x for x in items if isinstance(x, Discountable)]
    for cmd in lines[2 + n:2 + n + int(lines[1 + n])]:
        p = cmd.split()
        if p[0] == "discount":
            accepted = sum(1 for d in discountables if d.apply_discount(int(p[1])))
            print(f"Discount {p[1]}% accepted by {accepted} item(s)")
        elif p[0] == "total":
            print(f"Total due: {sum(x.amount_due() for x in payables)}")
        elif p[0] == "list":
            for x in payables:
                print(x.describe())
        elif p[0] == "largest":
            best = payables[0]
            for x in payables:
                if x.amount_due() > best.amount_due():
                    best = x
            print(f"Largest: {best.describe()}")

_hasa_main()
