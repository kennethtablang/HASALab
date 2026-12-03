class Vault:
    MAX_ATTEMPTS = 3

    def __init__(self, pin, balance):
        # TODO: private attributes: pin, balance, failed attempts, locked
        pass

    def __check_pin(self, pin):
        # TODO
        return False

    def deposit(self, amount):
        # TODO
        return False

    def withdraw(self, pin, amount):
        # TODO
        return ""

    def get_balance(self, pin):
        # TODO
        return -1

    def is_locked(self):
        # TODO
        return False
