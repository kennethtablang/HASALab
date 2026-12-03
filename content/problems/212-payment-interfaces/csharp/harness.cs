public static class HasaHarness
{
    public static void Main()
    {
        int n = int.Parse(Console.ReadLine()!);
        var payables = new List<IPayable>();
        var discountables = new List<IDiscountable>();
        for (int i = 0; i < n; i++)
        {
            string[] f = Console.ReadLine()!.Split('|');
            if (f[0] == "invoice")
            {
                var x = new Invoice(f[1], int.Parse(f[2]), int.Parse(f[3]));
                payables.Add(x);
                discountables.Add(x);
            }
            else if (f[0] == "salary") payables.Add(new Salary(f[1], int.Parse(f[2])));
            else
            {
                var x = new Subscription(f[1], int.Parse(f[2]), int.Parse(f[3]));
                payables.Add(x);
                discountables.Add(x);
            }
        }
        int q = int.Parse(Console.ReadLine()!);
        for (int i = 0; i < q; i++)
        {
            string[] p = Console.ReadLine()!.Split(' ');
            switch (p[0])
            {
                case "discount":
                    int accepted = 0;
                    foreach (var d in discountables) if (d.ApplyDiscount(int.Parse(p[1]))) accepted++;
                    Console.WriteLine($"Discount {p[1]}% accepted by {accepted} item(s)");
                    break;
                case "total": Console.WriteLine($"Total due: {payables.Sum(x => (long)x.AmountDue())}"); break;
                case "list": foreach (var x in payables) Console.WriteLine(x.Describe()); break;
                case "largest":
                    var best = payables[0];
                    foreach (var x in payables) if (x.AmountDue() > best.AmountDue()) best = x;
                    Console.WriteLine($"Largest: {best.Describe()}");
                    break;
            }
        }
    }
}
