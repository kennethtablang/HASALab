public class Product
{
    public string Code { get; }
    public string Name { get; }
    public int Price { get; }
    public Product(string code, string name, int price) { Code = code; Name = name; Price = price; }
}

public class Coupon
{
    public string Code { get; }
    public int Percent { get; }
    public int MinTotal { get; }
    public Coupon(string code, int percent, int minTotal) { Code = code; Percent = percent; MinTotal = minTotal; }
}

public class CartItem
{
    public Product Product { get; }
    public int Quantity { get; private set; }

    public CartItem(Product product, int quantity)
    {
        Product = product;
        // TODO
    }

    public void AddQuantity(int n)
    {
        // TODO
    }

    public int Subtotal()
    {
        // TODO
        return 0;
    }
}

public class Cart
{
    // TODO: the cart owns a list of CartItems, and may have a coupon

    public void Add(Product product, int qty)
    {
        // TODO
    }

    public int Remove(string code, int qty)
    {
        // TODO
        return 0;
    }

    public bool ApplyCoupon(Coupon coupon)
    {
        // TODO
        return false;
    }

    public int Subtotal()
    {
        // TODO
        return 0;
    }

    public int Discount()
    {
        // TODO
        return 0;
    }

    public int Total()
    {
        // TODO
        return 0;
    }

    public int ItemCount()
    {
        // TODO
        return 0;
    }

    public string Receipt()
    {
        // TODO
        return "";
    }
}
