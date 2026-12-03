// TODO: make Vehicle abstract
public class Vehicle {
    private final String plate;
    private final int dailyRate;
    private boolean available = true;

    protected Vehicle(String plate, int dailyRate) {
        this.plate = plate;
        this.dailyRate = dailyRate;
    }

    public String getPlate() { return plate; }
    public int getDailyRate() { return dailyRate; }
    public boolean isAvailable() { return available; }

    // TODO: make kind() and rentalCost(days) abstract
    public String kind() { return ""; }
    public int rentalCost(int days) { return 0; }

    public String quote(int days) {
        // TODO
        return "";
    }

    public boolean rent() {
        if (!available) return false;
        available = false;
        return true;
    }

    public boolean giveBack() {
        if (available) return false;
        available = true;
        return true;
    }
}

class Car extends Vehicle {
    private final int seats;

    public Car(String plate, int dailyRate, int seats) {
        super(plate, dailyRate);
        this.seats = seats;
    }

    public int getSeats() { return seats; }

    // TODO: override kind() and rentalCost(days)
}

class Motorcycle extends Vehicle {
    public Motorcycle(String plate, int dailyRate) { super(plate, dailyRate); }

    // TODO: override kind() and rentalCost(days)
}

class Truck extends Vehicle {
    private final int tons;

    public Truck(String plate, int dailyRate, int tons) {
        super(plate, dailyRate);
        this.tons = tons;
    }

    // TODO: override kind() and rentalCost(days)
}
