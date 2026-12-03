class Product {
    #name;
    #price = 0;
    #stock = 0;

    constructor(name, price, stock) {
        this.#name = name.trim() === '' ? 'Unnamed' : name.trim();
        this.price = price;
        this.stock = stock;
    }

    get name() { return this.#name; }

    get price() { return this.#price; }

    set price(value) {
        if (value >= 0) this.#price = value;
    }

    get stock() { return this.#stock; }

    set stock(value) {
        if (value >= 0) this.#stock = value;
    }

    applyDiscount(percent) {
        if (percent >= 1 && percent <= 90) this.#price = Math.floor(this.#price * (100 - percent) / 100);
    }

    sell(qty) {
        if (qty <= 0 || qty > this.#stock) return false;
        this.#stock -= qty;
        return true;
    }
}
