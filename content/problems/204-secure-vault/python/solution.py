class Vault:
    MAX_ATTEMPTS = 3

    def __init__(self, pin, balance):
        self.__pin = pin
        self.__balance = balance
        self.__failed = 0
        self.__locked = False

    def __check_pin(self, pin):
        if self.__locked:
            return False
        if pin == self.__pin:
            self.__failed = 0
            return True
        self.__failed += 1
        if self.__failed >= Vault.MAX_ATTEMPTS:
            self.__locked = True
        return False

    def deposit(self, amount):
        if amount <= 0:
            return False
        self.__balance += amount
        return True

    def withdraw(self, pin, amount):
        if self.__locked:
            return "LOCKED"
        if not self.__check_pin(pin):
            return "WRONG PIN"
        if amount <= 0:
            return "INVALID"
        if amount > self.__balance:
            return "INSUFFICIENT"
        self.__balance -= amount
        return "OK"

    def get_balance(self, pin):
        return self.__balance if self.__check_pin(pin) else -1

    def is_locked(self):
        return self.__locked
