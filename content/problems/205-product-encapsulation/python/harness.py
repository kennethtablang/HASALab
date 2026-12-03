def _hasa_main():
    import sys
    lines = sys.stdin.read().split("\n")
    name, price, stock = lines[0].split("|")
    p = Product(name, int(price), int(stock))
    for cmd in lines[2:2 + int(lines[1])]:
        c = cmd.split()
        if c[0] == "price":
            p.price = int(c[1])
        elif c[0] == "stock":
            p.stock = int(c[1])
        elif c[0] == "discount":
            p.apply_discount(int(c[1]))
        elif c[0] == "sell":
            print(("Sold " if p.sell(int(c[1])) else "Cannot sell ") + c[1])
        elif c[0] == "show":
            print(f"{p.name}: price {p.price}, stock {p.stock}")

_hasa_main()
