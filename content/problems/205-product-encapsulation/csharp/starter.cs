public class Product
{
    private int price;
    private int stock;

    public string Name { get; }

    public Product(string name, int price, int stock)
    {
        // TODO: a blank name becomes "Unnamed"; use the Price and Stock setters
        Name = name;
    }

    public int Price
    {
        get => price;
        set
        {
            // TODO: ignore negative values
        }
    }

    public int Stock
    {
        get => stock;
        set
        {
            // TODO: ignore negative values
        }
    }

    public void ApplyDiscount(int percent)
    {
        // TODO
    }

    public bool Sell(int qty)
    {
        // TODO
        return false;
    }
}
