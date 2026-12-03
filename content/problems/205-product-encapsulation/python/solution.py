class Product:
    def __init__(self, name, price, stock):
        self._name = name.strip() or "Unnamed"
        self._price = 0
        self._stock = 0
        self.price = price
        self.stock = stock

    @property
    def name(self):
        return self._name

    @property
    def price(self):
        return self._price

    @price.setter
    def price(self, value):
        if value >= 0:
            self._price = value

    @property
    def stock(self):
        return self._stock

    @stock.setter
    def stock(self, value):
        if value >= 0:
            self._stock = value

    def apply_discount(self, percent):
        if 1 <= percent <= 90:
            self._price = self._price * (100 - percent) // 100

    def sell(self, qty):
        if qty <= 0 or qty > self._stock:
            return False
        self._stock -= qty
        return True
