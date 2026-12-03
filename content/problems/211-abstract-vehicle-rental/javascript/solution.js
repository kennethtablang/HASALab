class Vehicle {
    #available = true;

    constructor(plate, dailyRate) {
        if (new.target === Vehicle) throw new TypeError('Vehicle is abstract');
        this.plate = plate;
        this.dailyRate = dailyRate;
    }

    kind() { throw new Error('kind() must be implemented by a subclass'); }
    rentalCost(days) { throw new Error('rentalCost() must be implemented by a subclass'); }

    quote(days) {
        return `${this.kind()} ${this.plate}: ${days} day(s) = ${this.rentalCost(days)}`;
    }

    isAvailable() { return this.#available; }

    rent() {
        if (!this.#available) return false;
        this.#available = false;
        return true;
    }

    giveBack() {
        if (this.#available) return false;
        this.#available = true;
        return true;
    }
}

class Car extends Vehicle {
    constructor(plate, dailyRate, seats) {
        super(plate, dailyRate);
        this.seats = seats;
    }

    kind() { return 'Car'; }

    rentalCost(days) {
        const cost = this.dailyRate * days;
        return days >= 7 ? Math.floor(cost * 90 / 100) : cost;
    }
}

class Motorcycle extends Vehicle {
    kind() { return 'Motorcycle'; }
    rentalCost(days) { return this.dailyRate * days + 50; }
}

class Truck extends Vehicle {
    constructor(plate, dailyRate, tons) {
        super(plate, dailyRate);
        this.tons = tons;
    }

    kind() { return 'Truck'; }
    rentalCost(days) { return this.dailyRate * days + 100 * this.tons; }
}
