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
        # TODO
        self.product = product
        self.quantity = 0

    def add_quantity(self, n):
        # TODO
        pass

    def subtotal(self):
        # TODO
        return 0


class Cart:
    def __init__(self):
        # TODO: the cart owns a list of CartItems, and may have a coupon
        pass

    def _find(self, code):
        # TODO
        return None

    def add(self, product, qty):
        # TODO
        pass

    def remove(self, code, qty):
        # TODO
        return 0

    def apply_coupon(self, coupon):
        # TODO
        return False

    def subtotal(self):
        # TODO
        return 0

    def discount(self):
        # TODO
        return 0

    def total(self):
        # TODO
        return 0

    def item_count(self):
        # TODO
        return 0

    def receipt(self):
        # TODO
        return ""
