// TODO: make Vehicle abstract
public class Vehicle
{
    public string Plate { get; }
    public int DailyRate { get; }
    public bool IsAvailable { get; private set; } = true;

    protected Vehicle(string plate, int dailyRate)
    {
        Plate = plate;
        DailyRate = dailyRate;
    }

    // TODO: make Kind() and RentalCost(days) abstract
    public virtual string Kind() => "";
    public virtual int RentalCost(int days) => 0;

    public string Quote(int days)
    {
        // TODO
        return "";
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

    // TODO: override Kind() and RentalCost(days)
}

public class Motorcycle : Vehicle
{
    public Motorcycle(string plate, int dailyRate) : base(plate, dailyRate) { }

    // TODO: override Kind() and RentalCost(days)
}

public class Truck : Vehicle
{
    public int Tons { get; }

    public Truck(string plate, int dailyRate, int tons) : base(plate, dailyRate) { Tons = tons; }

    // TODO: override Kind() and RentalCost(days)
}
