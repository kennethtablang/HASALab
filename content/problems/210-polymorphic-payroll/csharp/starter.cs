public class Employee
{
    public string Name { get; }

    public Employee(string name) { Name = name; }

    public virtual int Pay() => 0;
    public virtual string Title() => "Volunteer";
    public string Describe() => $"{Name} ({Title()}): {Pay()}";
}

public class SalariedEmployee : Employee
{
    private readonly int monthlySalary;

    public SalariedEmployee(string name, int monthlySalary) : base(name) { this.monthlySalary = monthlySalary; }

    // TODO: override Pay() and Title()
}

public class HourlyEmployee : Employee
{
    private readonly int hourlyRate;
    private readonly int hours;

    public HourlyEmployee(string name, int hourlyRate, int hours) : base(name)
    {
        this.hourlyRate = hourlyRate;
        this.hours = hours;
    }

    // TODO: override Pay() and Title()
}

public class CommissionEmployee : Employee
{
    private readonly int basePay;
    private readonly int sales;
    private readonly int percent;

    public CommissionEmployee(string name, int basePay, int sales, int percent) : base(name)
    {
        this.basePay = basePay;
        this.sales = sales;
        this.percent = percent;
    }

    // TODO: override Pay() and Title()
}
