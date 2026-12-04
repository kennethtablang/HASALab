class BankError(Exception):
    pass


class InsufficientFundsError(BankError):
    def __init__(self, account_id, shortfall):
        super().__init__(f"Insufficient funds in {account_id}")
        self.account_id = account_id
        self.shortfall = shortfall


class AccountNotFoundError(BankError):
    def __init__(self, account_id):
        super().__init__(f"No account {account_id}")
        self.account_id = account_id


class InvalidAmountError(BankError):
    def __init__(self, amount):
        super().__init__(f"Invalid amount {amount}")
        self.amount = amount


class Bank:
    def __init__(self):
        self._accounts = {}

    def _find(self, account_id):
        if account_id not in self._accounts:
            raise AccountNotFoundError(account_id)
        return self._accounts[account_id]

    def open(self, account_id, initial):
        if initial < 0:
            raise InvalidAmountError(initial)
        if account_id in self._accounts:
            raise BankError(f"Account {account_id} already exists")
        self._accounts[account_id] = initial

    def deposit(self, account_id, amount):
        if amount <= 0:
            raise InvalidAmountError(amount)
        self._accounts[account_id] = self._find(account_id) + amount

    def withdraw(self, account_id, amount):
        if amount <= 0:
            raise InvalidAmountError(amount)
        balance = self._find(account_id)
        if amount > balance:
            raise InsufficientFundsError(account_id, amount - balance)
        self._accounts[account_id] = balance - amount

    def transfer(self, source, target, amount):
        if amount <= 0:
            raise InvalidAmountError(amount)
        balance = self._find(source)
        self._find(target)
        if source == target:
            raise BankError("Cannot transfer to the same account")
        if amount > balance:
            raise InsufficientFundsError(source, amount - balance)
        self._accounts[source] -= amount
        self._accounts[target] += amount

    def balance(self, account_id):
        return self._find(account_id)

    def total(self):
        return sum(self._accounts.values())
