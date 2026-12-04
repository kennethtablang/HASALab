class BankError(Exception):
    pass


class InsufficientFundsError(BankError):
    def __init__(self, account_id, shortfall):
        # TODO: call super().__init__(message) and keep the data as attributes
        super().__init__("insufficient funds")
        self.account_id = ""
        self.shortfall = 0


class AccountNotFoundError(BankError):
    def __init__(self, account_id):
        # TODO
        super().__init__("account not found")
        self.account_id = ""


class InvalidAmountError(BankError):
    def __init__(self, amount):
        # TODO
        super().__init__("invalid amount")
        self.amount = 0


class Bank:
    def __init__(self):
        self._accounts = {}

    def _find(self, account_id):
        # TODO: raise AccountNotFoundError if the account doesn't exist
        return 0

    def open(self, account_id, initial):
        # TODO
        pass

    def deposit(self, account_id, amount):
        # TODO
        pass

    def withdraw(self, account_id, amount):
        # TODO
        pass

    def transfer(self, source, target, amount):
        # TODO
        pass

    def balance(self, account_id):
        # TODO
        return 0

    def total(self):
        # TODO
        return 0
