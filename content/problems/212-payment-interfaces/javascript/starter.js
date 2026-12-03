// JavaScript has no interfaces. The "contracts" are documentation only:
//   Payable:      amountDue() -> number, describe() -> string
//   Discountable: applyDiscount(percent) -> boolean
// A class "implements" them simply by having those methods (duck typing).

class Invoice {
    constructor(id, quantity, unitPrice) {
        // TODO
    }

    // TODO: amountDue(), describe() and applyDiscount(percent)
}

class Salary {
    constructor(employee, monthly) {
        // TODO
    }

    // TODO: amountDue() and describe() (a Salary is not Discountable)
}

class Subscription {
    constructor(service, monthlyFee, months) {
        // TODO
    }

    // TODO: amountDue(), describe() and applyDiscount(percent)
}
