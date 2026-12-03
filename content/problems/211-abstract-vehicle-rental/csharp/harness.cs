public static class HasaHarness
{
    public static void Main()
    {
        Console.WriteLine("Vehicle is abstract: " + (typeof(Vehicle).IsAbstract ? "yes" : "no"));
        int n = int.Parse(Console.ReadLine()!);
        var fleet = new List<Vehicle>();
        for (int i = 0; i < n; i++)
        {
            string[] f = Console.ReadLine()!.Split('|');
            fleet.Add(f[0] switch
            {
                "car" => new Car(f[1], int.Parse(f[2]), int.Parse(f[3])),
                "motorcycle" => new Motorcycle(f[1], int.Parse(f[2])),
                _ => new Truck(f[1], int.Parse(f[2]), int.Parse(f[3])),
            });
        }
        Vehicle Find(string plate) => fleet.First(v => v.Plate == plate);
        int q = int.Parse(Console.ReadLine()!);
        for (int i = 0; i < q; i++)
        {
            string[] p = Console.ReadLine()!.Split(' ');
            switch (p[0])
            {
                case "quote": Console.WriteLine(Find(p[1]).Quote(int.Parse(p[2]))); break;
                case "rent": Console.WriteLine(Find(p[1]).Rent() ? $"Rented {p[1]}" : $"{p[1]} is not available"); break;
                case "return": Console.WriteLine(Find(p[1]).GiveBack() ? $"Returned {p[1]}" : $"{p[1]} was not rented"); break;
                case "available":
                    var free = fleet.Where(v => v.IsAvailable).Select(v => v.Plate).ToList();
                    Console.WriteLine("Available: " + (free.Count > 0 ? string.Join(", ", free) : "none"));
                    break;
                case "cheapest":
                    int days = int.Parse(p[1]);
                    Vehicle? best = null;
                    foreach (var v in fleet)
                        if (v.IsAvailable && (best is null || v.RentalCost(days) < best.RentalCost(days))) best = v;
                    Console.WriteLine("Cheapest: " + (best?.Quote(days) ?? "none"));
                    break;
            }
        }
    }
}
