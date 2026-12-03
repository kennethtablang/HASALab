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
        self.invoice_id = invoice_id
        self.quantity = quantity
        self.unit_price = unit_price
        self.discount = 0

    def amount_due(self):
        return self.quantity * self.unit_price * (100 - self.discount) // 100

    def describe(self):
        return f"Invoice {self.invoice_id}: {self.amount_due()}"

    def apply_discount(self, percent):
        if not 1 <= percent <= 50:
            return False
        self.discount = percent
        return True


class Salary(Payable):
    def __init__(self, employee, monthly):
        self.employee = employee
        self.monthly = monthly

    def amount_due(self):
        return self.monthly - self.monthly * 12 // 100

    def describe(self):
        return f"Salary for {self.employee}: {self.amount_due()}"


class Subscription(Payable, Discountable):
    def __init__(self, service, monthly_fee, months):
        self.service = service
        self.monthly_fee = monthly_fee
        self.months = months
        self.discount = 0

    def amount_due(self):
        return self.monthly_fee * self.months * (100 - self.discount) // 100

    def describe(self):
        return f"Subscription {self.service} x{self.months}: {self.amount_due()}"

    def apply_discount(self, percent):
        if not 1 <= percent <= 50:
            return False
        self.discount = percent
        return True
