public static class HasaHarness
{
    public static void Main()
    {
        int q = int.Parse(Console.ReadLine()!);
        var tickets = new List<Ticket>();
        for (int i = 0; i < q; i++)
        {
            string line = Console.ReadLine()!;
            int space = line.IndexOf(' ');
            string word = space < 0 ? line : line[..space];
            string rest = space < 0 ? "" : line[(space + 1)..];
            switch (word)
            {
                case "new":
                    var t = new Ticket(rest);
                    tickets.Add(t);
                    Console.WriteLine($"Ticket #{t.Number} issued to {rest}");
                    break;
                case "count": Console.WriteLine($"Issued: {Ticket.IssuedCount}"); break;
                case "reset": Ticket.ResetCounter(); Console.WriteLine("Counter reset"); break;
                case "info":
                    var k = tickets[int.Parse(rest) - 1];
                    Console.WriteLine($"Ticket #{k.Number} belongs to {k.Holder}");
                    break;
            }
        }
    }
}
