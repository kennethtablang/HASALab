from abc import ABC, abstractmethod


# TODO: make Vehicle abstract: inherit from ABC
class Vehicle:
    def __init__(self, plate, daily_rate):
        self.plate = plate
        self.daily_rate = daily_rate
        self._available = True

    # TODO: make kind() and rental_cost(days) abstract with @abstractmethod
    def kind(self):
        return ""

    def rental_cost(self, days):
        return 0

    def quote(self, days):
        # TODO
        return ""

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

    # TODO: implement kind() and rental_cost(days)


class Motorcycle(Vehicle):
    # TODO: implement kind() and rental_cost(days)
    pass


class Truck(Vehicle):
    def __init__(self, plate, daily_rate, tons):
        super().__init__(plate, daily_rate)
        self.tons = tons

    # TODO: implement kind() and rental_cost(days)
