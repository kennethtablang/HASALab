from abc import ABC, abstractmethod


class Payable(ABC):
    @abstractmethod
    def amount_due(self): ...

    @abstractmethod
    def describe(self): ...


class Discountable(ABC):
    @abstractmethod
    def apply_discount(self, percent): ...


class Invoice(Payable, Discountable):
    def __init__(self, invoice_id, quantity, unit_price):
        # TODO
        pass

    def amount_due(self):
        # TODO
        return 0

    def describe(self):
        # TODO
        return ""

    def apply_discount(self, percent):
        # TODO
        return False


class Salary(Payable):
    def __init__(self, employee, monthly):
        # TODO
        pass

    def amount_due(self):
        # TODO
        return 0

    def describe(self):
        # TODO
        return ""


class Subscription(Payable, Discountable):
    def __init__(self, service, monthly_fee, months):
        # TODO
        pass

    def amount_due(self):
        # TODO
        return 0

    def describe(self):
        # TODO
        return ""

    def apply_discount(self, percent):
        # TODO
        return False
