class Vehicle {
    #available = true;

    constructor(plate, dailyRate) {
        // TODO: JavaScript has no "abstract" keyword: throw a TypeError when new.target === Vehicle
        this.plate = plate;
        this.dailyRate = dailyRate;
    }

    // TODO: "abstract" methods: throw an Error so a subclass that forgets them fails loudly
    kind() { return ''; }
    rentalCost(days) { return 0; }

    quote(days) {
        // TODO
        return "";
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

    // TODO: implement kind() and rentalCost(days)
}

class Motorcycle extends Vehicle {
    // TODO: implement kind() and rentalCost(days)
}

class Truck extends Vehicle {
    constructor(plate, dailyRate, tons) {
        super(plate, dailyRate);
        this.tons = tons;
    }

    // TODO: implement kind() and rentalCost(days)
}
