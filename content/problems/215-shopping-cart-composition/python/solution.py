class Product:
    def __init__(self, code, name, price):
        self.code = code
        self.name = name
        self.price = price


class Coupon:
    def __init__(self, code, percent, min_total):
        self.code = code
        self.percent = percent
        self.min_total = min_total


class CartItem:
    def __init__(self, product, quantity):
        self.product = product
        self.quantity = quantity

    def add_quantity(self, n):
        self.quantity += n

    def subtotal(self):
        return self.product.price * self.quantity


class Cart:
    def __init__(self):
        self._items = []
        self._coupon = None

    def _find(self, code):
        for item in self._items:
            if item.product.code == code:
                return item
        return None

    def add(self, product, qty):
        item = self._find(product.code)
        if item:
            item.add_quantity(qty)
        else:
            self._items.append(CartItem(product, qty))

    def remove(self, code, qty):
        item = self._find(code)
        if item is None:
            return 0
        removed = min(qty, item.quantity)
        item.add_quantity(-removed)
        if item.quantity == 0:
            self._items.remove(item)
        return removed

    def apply_coupon(self, coupon):
        if self.subtotal() < coupon.min_total:
            return False
        self._coupon = coupon
        return True

    def subtotal(self):
        return sum(item.subtotal() for item in self._items)

    def discount(self):
        if self._coupon is None or self.subtotal() < self._coupon.min_total:
            return 0
        return self.subtotal() * self._coupon.percent // 100

    def total(self):
        return self.subtotal() - self.discount()

    def item_count(self):
        return sum(item.quantity for item in self._items)

    def receipt(self):
        if not self._items:
            return "Cart is empty"
        lines = [f"{i.quantity} x {i.product.name} @ {i.product.price} = {i.subtotal()}" for i in self._items]
        lines.append(f"Subtotal: {self.subtotal()}")
        if self.discount() > 0:
            lines.append(f"Coupon {self._coupon.code}: -{self.discount()}")
        lines.append(f"Total: {self.total()}")
        return "\n".join(lines)
