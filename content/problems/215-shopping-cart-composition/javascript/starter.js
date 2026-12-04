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
        // TODO
    }

    addQuantity(n) {
        // TODO
    }

    subtotal() {
        // TODO
        return 0;
    }
}

class Cart {
    // TODO: the cart owns an array of CartItems, and may have a coupon

    add(product, qty) {
        // TODO
    }

    remove(code, qty) {
        // TODO
        return 0;
    }

    applyCoupon(coupon) {
        // TODO
        return false;
    }

    subtotal() {
        // TODO
        return 0;
    }

    discount() {
        // TODO
        return 0;
    }

    total() {
        // TODO
        return 0;
    }

    itemCount() {
        // TODO
        return 0;
    }

    receipt() {
        // TODO
        return "";
    }
}
