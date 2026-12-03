public static class HasaHarness
{
    public static void Main()
    {
        string[] first = Console.ReadLine()!.Split(' ');
        var vault = new Vault(first[0], int.Parse(first[1]));
        int q = int.Parse(Console.ReadLine()!);
        for (int i = 0; i < q; i++)
        {
            string[] p = Console.ReadLine()!.Split(' ');
            switch (p[0])
            {
                case "deposit": Console.WriteLine(vault.Deposit(int.Parse(p[1])) ? "OK" : "INVALID"); break;
                case "withdraw": Console.WriteLine(vault.Withdraw(p[1], int.Parse(p[2]))); break;
                case "balance": int b = vault.GetBalance(p[1]); Console.WriteLine(b == -1 ? "DENIED" : b.ToString()); break;
                case "locked": Console.WriteLine(vault.IsLocked() ? "yes" : "no"); break;
            }
        }
    }
}
