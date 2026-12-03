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
    // TODO: fields, and the constructor body

    public Invoice(string id, int quantity, int unitPrice)
    {
        // TODO
    }

    public int AmountDue()
    {
        // TODO
        return 0;
    }

    public string Describe()
    {
        // TODO
        return "";
    }

    public bool ApplyDiscount(int percent)
    {
        // TODO
        return false;
    }
}

public class Salary : IPayable
{
    // TODO: fields, and the constructor body

    public Salary(string employee, int monthly)
    {
        // TODO
    }

    public int AmountDue()
    {
        // TODO
        return 0;
    }

    public string Describe()
    {
        // TODO
        return "";
    }
}

public class Subscription : IPayable, IDiscountable
{
    // TODO: fields, and the constructor body

    public Subscription(string service, int monthlyFee, int months)
    {
        // TODO
    }

    public int AmountDue()
    {
        // TODO
        return 0;
    }

    public string Describe()
    {
        // TODO
        return "";
    }

    public bool ApplyDiscount(int percent)
    {
        // TODO
        return false;
    }
}
