class Ticket {
    // TODO: a static field (shared by all tickets) that counts tickets issued

    constructor(holder) {
        // TODO: increase the shared counter and take its value as this ticket's number
        this.number = 0;
        this.holder = holder;
    }

    static issuedCount() {
        // TODO
        return 0;
    }

    static resetCounter() {
        // TODO
    }
}
