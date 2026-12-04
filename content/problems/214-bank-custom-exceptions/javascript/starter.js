class BankError extends Error {
    constructor(message) {
        super(message);
        this.name = 'BankError';
    }
}

class InsufficientFundsError extends BankError {
    constructor(accountId, shortfall) {
        // TODO: call super(message) first, then keep the data as properties
        super('insufficient funds');
    }
}

class AccountNotFoundError extends BankError {
    constructor(accountId) {
        // TODO
        super('account not found');
    }
}

class InvalidAmountError extends BankError {
    constructor(amount) {
        // TODO
        super('invalid amount');
    }
}

class Bank {
    #accounts = new Map();

    #find(id) {
        // TODO: throw AccountNotFoundError if the account doesn't exist
        return 0;
    }

    open(id, initial) {
        // TODO
    }

    deposit(id, amount) {
        // TODO
    }

    withdraw(id, amount) {
        // TODO
    }

    transfer(from, to, amount) {
        // TODO
    }

    balance(id) {
        // TODO
        return 0;
    }

    total() {
        // TODO
        return 0;
    }
}
