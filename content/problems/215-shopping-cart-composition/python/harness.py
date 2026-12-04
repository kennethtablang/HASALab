def _hasa_main():
    import sys
    lines = sys.stdin.read().split("\n")
    pos = 0
    def next_line():
        nonlocal pos
        pos += 1
        return lines[pos - 1]
    products, coupons = {}, {}
    for _ in range(int(next_line())):
        code, name, price = next_line().split("|")
        products[code] = Product(code, name, int(price))
    for _ in range(int(next_line())):
        code, percent, minimum = next_line().split("|")
        coupons[code] = Coupon(code, int(percent), int(minimum))
    cart = Cart()
    for _ in range(int(next_line())):
        p = next_line().split()
        if p[0] == "add":
            cart.add(products[p[1]], int(p[2]))
            print(f"Added {p[2]} x {products[p[1]].name}")
        elif p[0] == "remove":
            removed = cart.remove(p[1], int(p[2]))
            print(f"Removed {removed} x {products[p[1]].name}" if removed else f"{p[1]} is not in the cart")
        elif p[0] == "coupon":
            c = coupons[p[1]]
            print(f"Coupon {c.code} applied" if cart.apply_coupon(c) else f"Coupon {c.code} needs at least {c.min_total}")
        elif p[0] == "count":
            print(f"Items: {cart.item_count()}")
        elif p[0] == "receipt":
            print(cart.receipt())

_hasa_main()
