public static class HasaHarness
{
    public static void Main()
    {
        int n = int.Parse(Console.ReadLine()!);
        var items = new List<Notification>();
        for (int i = 0; i < n; i++)
        {
            string[] f = Console.ReadLine()!.Split('|');
            items.Add(f[0] switch
            {
                "email" => new EmailNotification(f[1], f[2]),
                "sms" => new SmsNotification(f[1], f[2]),
                "urgent" => new UrgentSms(f[1], f[2]),
                _ => new Notification(f[1], f[2]),
            });
        }
        int total = 0;
        foreach (var item in items)
        {
            Console.WriteLine($"{item.Send()} (cost {item.Cost()})");
            total += item.Cost();
        }
        Console.WriteLine($"Total cost: {total}");
    }
}
