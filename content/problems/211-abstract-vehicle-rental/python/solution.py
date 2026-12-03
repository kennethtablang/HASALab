from abc import ABC, abstractmethod


class Vehicle(ABC):
    def __init__(self, plate, daily_rate):
        self.plate = plate
        self.daily_rate = daily_rate
        self._available = True

    @abstractmethod
    def kind(self):
        ...

    @abstractmethod
    def rental_cost(self, days):
        ...

    def quote(self, days):
        return f"{self.kind()} {self.plate}: {days} day(s) = {self.rental_cost(days)}"

    def is_available(self):
        return self._available

    def rent(self):
        if not self._available:
            return False
        self._available = False
        return True

    def give_back(self):
        if self._available:
            return False
        self._available = True
        return True


class Car(Vehicle):
    def __init__(self, plate, daily_rate, seats):
        super().__init__(plate, daily_rate)
        self.seats = seats

    def kind(self):
        return "Car"

    def rental_cost(self, days):
        cost = self.daily_rate * days
        return cost * 90 // 100 if days >= 7 else cost


class Motorcycle(Vehicle):
    def kind(self):
        return "Motorcycle"

    def rental_cost(self, days):
        return self.daily_rate * days + 50


class Truck(Vehicle):
    def __init__(self, plate, daily_rate, tons):
        super().__init__(plate, daily_rate)
        self.tons = tons

    def kind(self):
        return "Truck"

    def rental_cost(self, days):
        return self.daily_rate * days + 100 * self.tons
