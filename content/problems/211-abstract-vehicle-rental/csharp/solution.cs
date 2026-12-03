public abstract class Vehicle
{
    public string Plate { get; }
    public int DailyRate { get; }
    public bool IsAvailable { get; private set; } = true;

    protected Vehicle(string plate, int dailyRate)
    {
        Plate = plate;
        DailyRate = dailyRate;
    }

    public abstract string Kind();
    public abstract int RentalCost(int days);

    public string Quote(int days)
    {
        return $"{Kind()} {Plate}: {days} day(s) = {RentalCost(days)}";
    }

    public bool Rent()
    {
        if (!IsAvailable) return false;
        IsAvailable = false;
        return true;
    }

    public bool GiveBack()
    {
        if (IsAvailable) return false;
        IsAvailable = true;
        return true;
    }
}

public class Car : Vehicle
{
    public int Seats { get; }

    public Car(string plate, int dailyRate, int seats) : base(plate, dailyRate) { Seats = seats; }

    public override string Kind() => "Car";

    public override int RentalCost(int days)
    {
        int cost = DailyRate * days;
        return days >= 7 ? cost * 90 / 100 : cost;
    }
}

public class Motorcycle : Vehicle
{
    public Motorcycle(string plate, int dailyRate) : base(plate, dailyRate) { }

    public override string Kind() => "Motorcycle";
    public override int RentalCost(int days) => DailyRate * days + 50;
}

public class Truck : Vehicle
{
    public int Tons { get; }

    public Truck(string plate, int dailyRate, int tons) : base(plate, dailyRate) { Tons = tons; }

    public override string Kind() => "Truck";
    public override int RentalCost(int days) => DailyRate * days + 100 * Tons;
}
