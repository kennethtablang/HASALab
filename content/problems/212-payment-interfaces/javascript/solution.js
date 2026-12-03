// JavaScript has no interfaces. The "contracts" are documentation only:
//   Payable:      amountDue() -> number, describe() -> string
//   Discountable: applyDiscount(percent) -> boolean
// A class "implements" them simply by having those methods (duck typing).

class Invoice {
    constructor(id, quantity, unitPrice) {
        this.id = id;
        this.quantity = quantity;
        this.unitPrice = unitPrice;
        this.discount = 0;
    }

    amountDue() { return Math.floor(this.quantity * this.unitPrice * (100 - this.discount) / 100); }

    describe() { return `Invoice ${this.id}: ${this.amountDue()}`; }

    applyDiscount(percent) {
        if (percent < 1 || percent > 50) return false;
        this.discount = percent;
        return true;
    }
}

class Salary {
    constructor(employee, monthly) {
        this.employee = employee;
        this.monthly = monthly;
    }

    amountDue() { return this.monthly - Math.floor(this.monthly * 12 / 100); }

    describe() { return `Salary for ${this.employee}: ${this.amountDue()}`; }
}

class Subscription {
    constructor(service, monthlyFee, months) {
        this.service = service;
        this.monthlyFee = monthlyFee;
        this.months = months;
        this.discount = 0;
    }

    amountDue() { return Math.floor(this.monthlyFee * this.months * (100 - this.discount) / 100); }

    describe() { return `Subscription ${this.service} x${this.months}: ${this.amountDue()}`; }

    applyDiscount(percent) {
        if (percent < 1 || percent > 50) return false;
        this.discount = percent;
        return true;
    }
}
