public interface IPayable
{
    int AmountDue();
    string Describe();
}

public interface IDiscountable
{
    bool ApplyDiscount(int percent);
}

public class Invoice : IPayable, IDiscountable
{
    private readonly string id;
    private readonly int quantity;
    private readonly int unitPrice;
    private int discount;

    public Invoice(string id, int quantity, int unitPrice)
    {
        this.id = id;
        this.quantity = quantity;
        this.unitPrice = unitPrice;
    }

    public int AmountDue()
    {
        return quantity * unitPrice * (100 - discount) / 100;
    }

    public string Describe()
    {
        return $"Invoice {id}: {AmountDue()}";
    }

    public bool ApplyDiscount(int percent)
    {
        if (percent < 1 || percent > 50) return false;
        discount = percent;
        return true;
    }
}

public class Salary : IPayable
{
    private readonly string employee;
    private readonly int monthly;

    public Salary(string employee, int monthly)
    {
        this.employee = employee;
        this.monthly = monthly;
    }

    public int AmountDue()
    {
        return monthly - monthly * 12 / 100;
    }

    public string Describe()
    {
        return $"Salary for {employee}: {AmountDue()}";
    }
}

public class Subscription : IPayable, IDiscountable
{
    private readonly string service;
    private readonly int monthlyFee;
    private readonly int months;
    private int discount;

    public Subscription(string service, int monthlyFee, int months)
    {
        this.service = service;
        this.monthlyFee = monthlyFee;
        this.months = months;
    }

    public int AmountDue()
    {
        return monthlyFee * months * (100 - discount) / 100;
    }

    public string Describe()
    {
        return $"Subscription {service} x{months}: {AmountDue()}";
    }

    public bool ApplyDiscount(int percent)
    {
        if (percent < 1 || percent > 50) return false;
        discount = percent;
        return true;
    }
}
