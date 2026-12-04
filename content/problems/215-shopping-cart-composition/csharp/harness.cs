public static class HasaHarness
{
    public static void Main()
    {
        var products = new Dictionary<string, Product>();
        var coupons = new Dictionary<string, Coupon>();
        int p = int.Parse(Console.ReadLine()!);
        for (int i = 0; i < p; i++)
        {
            string[] f = Console.ReadLine()!.Split('|');
            products[f[0]] = new Product(f[0], f[1], int.Parse(f[2]));
        }
        int c = int.Parse(Console.ReadLine()!);
        for (int i = 0; i < c; i++)
        {
            string[] f = Console.ReadLine()!.Split('|');
            coupons[f[0]] = new Coupon(f[0], int.Parse(f[1]), int.Parse(f[2]));
        }
        var cart = new Cart();
        int q = int.Parse(Console.ReadLine()!);
        for (int i = 0; i < q; i++)
        {
            string[] a = Console.ReadLine()!.Split(' ');
            switch (a[0])
            {
                case "add": cart.Add(products[a[1]], int.Parse(a[2])); Console.WriteLine($"Added {a[2]} x {products[a[1]].Name}"); break;
                case "remove":
                    int removed = cart.Remove(a[1], int.Parse(a[2]));
                    Console.WriteLine(removed > 0 ? $"Removed {removed} x {products[a[1]].Name}" : $"{a[1]} is not in the cart");
                    break;
                case "coupon":
                    var coupon = coupons[a[1]];
                    Console.WriteLine(cart.ApplyCoupon(coupon) ? $"Coupon {coupon.Code} applied" : $"Coupon {coupon.Code} needs at least {coupon.MinTotal}");
                    break;
                case "count": Console.WriteLine($"Items: {cart.ItemCount()}"); break;
                case "receipt": Console.WriteLine(cart.Receipt()); break;
            }
        }
    }
}
