public abstract class Vehicle {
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

    public abstract String kind();
    public abstract int rentalCost(int days);

    public String quote(int days) {
        return kind() + " " + plate + ": " + days + " day(s) = " + rentalCost(days);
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

    @Override
    public String kind() { return "Car"; }

    @Override
    public int rentalCost(int days) {
        int cost = getDailyRate() * days;
        return days >= 7 ? cost * 90 / 100 : cost;
    }
}

class Motorcycle extends Vehicle {
    public Motorcycle(String plate, int dailyRate) { super(plate, dailyRate); }

    @Override
    public String kind() { return "Motorcycle"; }

    @Override
    public int rentalCost(int days) { return getDailyRate() * days + 50; }
}

class Truck extends Vehicle {
    private final int tons;

    public Truck(String plate, int dailyRate, int tons) {
        super(plate, dailyRate);
        this.tons = tons;
    }

    @Override
    public String kind() { return "Truck"; }

    @Override
    public int rentalCost(int days) { return getDailyRate() * days + 100 * tons; }
}
