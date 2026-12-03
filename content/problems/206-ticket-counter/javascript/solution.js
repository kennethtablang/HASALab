class Ticket {
    static #count = 0;

    constructor(holder) {
        Ticket.#count++;
        this.number = Ticket.#count;
        this.holder = holder;
    }

    static issuedCount() {
        return Ticket.#count;
    }

    static resetCounter() {
        Ticket.#count = 0;
    }
}
