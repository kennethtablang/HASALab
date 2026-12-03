public class Product
{
    private int price;
    private int stock;

    public string Name { get; }

    public Product(string name, int price, int stock)
    {
        Name = string.IsNullOrWhiteSpace(name) ? "Unnamed" : name.Trim();
        Price = price;
        Stock = stock;
    }

    public int Price
    {
        get => price;
        set
        {
            if (value >= 0) price = value;
        }
    }

    public int Stock
    {
        get => stock;
        set
        {
            if (value >= 0) stock = value;
        }
    }

    public void ApplyDiscount(int percent)
    {
        if (percent >= 1 && percent <= 90) price = price * (100 - percent) / 100;
    }

    public bool Sell(int qty)
    {
        if (qty <= 0 || qty > stock) return false;
        stock -= qty;
        return true;
    }
}
