class Product {
    #name;
    #price = 0;
    #stock = 0;

    constructor(name, price, stock) {
        // TODO: a blank name becomes "Unnamed"; use the price and stock setters
        this.#name = name;
    }

    get name() { return this.#name; }

    get price() { return this.#price; }

    set price(value) {
        // TODO: ignore negative values
    }

    get stock() { return this.#stock; }

    set stock(value) {
        // TODO: ignore negative values
    }

    applyDiscount(percent) {
        // TODO
    }

    sell(qty) {
        // TODO
        return false;
    }
}
