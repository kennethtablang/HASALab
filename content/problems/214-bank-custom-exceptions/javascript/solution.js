class BankError extends Error {
    constructor(message) {
        super(message);
        this.name = 'BankError';
    }
}

class InsufficientFundsError extends BankError {
    constructor(accountId, shortfall) {
        super(`Insufficient funds in ${accountId}`);
        this.name = 'InsufficientFundsError';
        this.accountId = accountId;
        this.shortfall = shortfall;
    }
}

class AccountNotFoundError extends BankError {
    constructor(accountId) {
        super(`No account ${accountId}`);
        this.name = 'AccountNotFoundError';
        this.accountId = accountId;
    }
}

class InvalidAmountError extends BankError {
    constructor(amount) {
        super(`Invalid amount ${amount}`);
        this.name = 'InvalidAmountError';
        this.amount = amount;
    }
}

class Bank {
    #accounts = new Map();

    #find(id) {
        if (!this.#accounts.has(id)) throw new AccountNotFoundError(id);
        return this.#accounts.get(id);
    }

    open(id, initial) {
        if (initial < 0) throw new InvalidAmountError(initial);
        if (this.#accounts.has(id)) throw new BankError(`Account ${id} already exists`);
        this.#accounts.set(id, initial);
    }

    deposit(id, amount) {
        if (amount <= 0) throw new InvalidAmountError(amount);
        this.#accounts.set(id, this.#find(id) + amount);
    }

    withdraw(id, amount) {
        if (amount <= 0) throw new InvalidAmountError(amount);
        const balance = this.#find(id);
        if (amount > balance) throw new InsufficientFundsError(id, amount - balance);
        this.#accounts.set(id, balance - amount);
    }

    transfer(from, to, amount) {
        if (amount <= 0) throw new InvalidAmountError(amount);
        const balance = this.#find(from);
        const target = this.#find(to);
        if (from === to) throw new BankError('Cannot transfer to the same account');
        if (amount > balance) throw new InsufficientFundsError(from, amount - balance);
        this.#accounts.set(from, balance - amount);
        this.#accounts.set(to, target + amount);
    }

    balance(id) {
        return this.#find(id);
    }

    total() {
        let sum = 0;
        for (const b of this.#accounts.values()) sum += b;
        return sum;
    }
}
