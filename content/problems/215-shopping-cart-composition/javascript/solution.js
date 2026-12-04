class Product {
    constructor(code, name, price) {
        this.code = code;
        this.name = name;
        this.price = price;
    }
}

class Coupon {
    constructor(code, percent, minTotal) {
        this.code = code;
        this.percent = percent;
        this.minTotal = minTotal;
    }
}

class CartItem {
    constructor(product, quantity) {
        this.product = product;
        this.quantity = quantity;
    }

    addQuantity(n) {
        this.quantity += n;
    }

    subtotal() {
        return this.product.price * this.quantity;
    }
}

class Cart {
    #items = [];
    #coupon = null;

    add(product, qty) {
        const item = this.#items.find(i => i.product.code === product.code);
        if (item) item.addQuantity(qty);
        else this.#items.push(new CartItem(product, qty));
    }

    remove(code, qty) {
        const index = this.#items.findIndex(i => i.product.code === code);
        if (index < 0) return 0;
        const item = this.#items[index];
        const removed = Math.min(qty, item.quantity);
        item.addQuantity(-removed);
        if (item.quantity === 0) this.#items.splice(index, 1);
        return removed;
    }

    applyCoupon(coupon) {
        if (this.subtotal() < coupon.minTotal) return false;
        this.#coupon = coupon;
        return true;
    }

    subtotal() {
        return this.#items.reduce((sum, i) => sum + i.subtotal(), 0);
    }

    discount() {
        if (!this.#coupon || this.subtotal() < this.#coupon.minTotal) return 0;
        return Math.floor(this.subtotal() * this.#coupon.percent / 100);
    }

    total() {
        return this.subtotal() - this.discount();
    }

    itemCount() {
        return this.#items.reduce((sum, i) => sum + i.quantity, 0);
    }

    receipt() {
        if (this.#items.length === 0) return 'Cart is empty';
        const lines = this.#items.map(i => `${i.quantity} x ${i.product.name} @ ${i.product.price} = ${i.subtotal()}`);
        lines.push(`Subtotal: ${this.subtotal()}`);
        if (this.discount() > 0) lines.push(`Coupon ${this.#coupon.code}: -${this.discount()}`);
        lines.push(`Total: ${this.total()}`);
        return lines.join('\n');
    }
}
