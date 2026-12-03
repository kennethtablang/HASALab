class Vault {
    static MAX_ATTEMPTS = 3;

    #pin;
    #balance;
    #failed = 0;
    #locked = false;

    constructor(pin, balance) {
        this.#pin = pin;
        this.#balance = balance;
    }

    #checkPin(pin) {
        if (this.#locked) return false;
        if (pin === this.#pin) {
            this.#failed = 0;
            return true;
        }
        this.#failed++;
        if (this.#failed >= Vault.MAX_ATTEMPTS) this.#locked = true;
        return false;
    }

    deposit(amount) {
        if (amount <= 0) return false;
        this.#balance += amount;
        return true;
    }

    withdraw(pin, amount) {
        if (this.#locked) return "LOCKED";
        if (!this.#checkPin(pin)) return "WRONG PIN";
        if (amount <= 0) return "INVALID";
        if (amount > this.#balance) return "INSUFFICIENT";
        this.#balance -= amount;
        return "OK";
    }

    getBalance(pin) {
        return this.#checkPin(pin) ? this.#balance : -1;
    }

    isLocked() {
        return this.#locked;
    }
}
