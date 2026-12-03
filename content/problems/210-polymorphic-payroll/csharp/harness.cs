public static class HasaHarness
{
    public static void Main()
    {
        int n = int.Parse(Console.ReadLine()!);
        var staff = new List<Employee>();
        for (int i = 0; i < n; i++)
        {
            string[] f = Console.ReadLine()!.Split('|');
            staff.Add(f[0] switch
            {
                "salaried" => new SalariedEmployee(f[1], int.Parse(f[2])),
                "hourly" => new HourlyEmployee(f[1], int.Parse(f[2]), int.Parse(f[3])),
                "commission" => new CommissionEmployee(f[1], int.Parse(f[2]), int.Parse(f[3]), int.Parse(f[4])),
                _ => new Employee(f[1]),
            });
        }
        Employee best = staff[0];
        long total = 0;
        foreach (var e in staff)
        {
            Console.WriteLine(e.Describe());
            total += e.Pay();
            if (e.Pay() > best.Pay()) best = e;
        }
        Console.WriteLine($"Total payroll: {total}");
        Console.WriteLine($"Highest paid: {best.Describe()}");
    }
}
