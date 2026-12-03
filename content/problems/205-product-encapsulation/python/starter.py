class Product:
    def __init__(self, name, price, stock):
        # TODO: start price and stock at 0, then use the setters
        self._name = name
        self._price = 0
        self._stock = 0

    @property
    def name(self):
        return self._name

    @property
    def price(self):
        return self._price

    @price.setter
    def price(self, value):
        # TODO: ignore negative values
        pass

    @property
    def stock(self):
        return self._stock

    @stock.setter
    def stock(self, value):
        # TODO: ignore negative values
        pass

    def apply_discount(self, percent):
        # TODO
        pass

    def sell(self, qty):
        # TODO
        return False
