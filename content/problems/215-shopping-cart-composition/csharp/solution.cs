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
        Quantity = quantity;
    }

    public void AddQuantity(int n)
    {
        Quantity += n;
    }

    public int Subtotal()
    {
        return Product.Price * Quantity;
    }
}

public class Cart
{
    private readonly List<CartItem> items = new();
    private Coupon? coupon;

    public void Add(Product product, int qty)
    {
        var item = items.Find(i => i.Product.Code == product.Code);
        if (item is not null) item.AddQuantity(qty);
        else items.Add(new CartItem(product, qty));
    }

    public int Remove(string code, int qty)
    {
        var item = items.Find(i => i.Product.Code == code);
        if (item is null) return 0;
        int removed = Math.Min(qty, item.Quantity);
        item.AddQuantity(-removed);
        if (item.Quantity == 0) items.Remove(item);
        return removed;
    }

    public bool ApplyCoupon(Coupon coupon)
    {
        if (Subtotal() < coupon.MinTotal) return false;
        this.coupon = coupon;
        return true;
    }

    public int Subtotal()
    {
        return items.Sum(i => i.Subtotal());
    }

    public int Discount()
    {
        if (coupon is null || Subtotal() < coupon.MinTotal) return 0;
        return Subtotal() * coupon.Percent / 100;
    }

    public int Total()
    {
        return Subtotal() - Discount();
    }

    public int ItemCount()
    {
        return items.Sum(i => i.Quantity);
    }

    public string Receipt()
    {
        if (items.Count == 0) return "Cart is empty";
        var lines = items.Select(i => $"{i.Quantity} x {i.Product.Name} @ {i.Product.Price} = {i.Subtotal()}").ToList();
        lines.Add($"Subtotal: {Subtotal()}");
        if (Discount() > 0) lines.Add($"Coupon {coupon!.Code}: -{Discount()}");
        lines.Add($"Total: {Total()}");
        return string.Join("\n", lines);
    }
}
