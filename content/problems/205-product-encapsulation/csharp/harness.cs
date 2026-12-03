public static class HasaHarness
{
    public static void Main()
    {
        string[] f = Console.ReadLine()!.Split('|');
        var p = new Product(f[0], int.Parse(f[1]), int.Parse(f[2]));
        int q = int.Parse(Console.ReadLine()!);
        for (int i = 0; i < q; i++)
        {
            string[] c = Console.ReadLine()!.Split(' ');
            switch (c[0])
            {
                case "price": p.Price = int.Parse(c[1]); break;
                case "stock": p.Stock = int.Parse(c[1]); break;
                case "discount": p.ApplyDiscount(int.Parse(c[1])); break;
                case "sell": Console.WriteLine((p.Sell(int.Parse(c[1])) ? "Sold " : "Cannot sell ") + c[1]); break;
                case "show": Console.WriteLine($"{p.Name}: price {p.Price}, stock {p.Stock}"); break;
            }
        }
    }
}
