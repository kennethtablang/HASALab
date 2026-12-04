public static class HasaHarness
{
    public static void Main()
    {
        var bank = new Bank();
        int q = int.Parse(Console.ReadLine()!);
        for (int i = 0; i < q; i++)
        {
            string[] p = Console.ReadLine()!.Split(' ');
            try
            {
                switch (p[0])
                {
                    case "open": bank.Open(p[1], int.Parse(p[2])); Console.WriteLine($"Opened {p[1]} with {p[2]}"); break;
                    case "deposit": bank.Deposit(p[1], int.Parse(p[2])); Console.WriteLine($"{p[1]}: {bank.Balance(p[1])}"); break;
                    case "withdraw": bank.Withdraw(p[1], int.Parse(p[2])); Console.WriteLine($"{p[1]}: {bank.Balance(p[1])}"); break;
                    case "transfer":
                        bank.Transfer(p[1], p[2], int.Parse(p[3]));
                        Console.WriteLine($"{p[1]}: {bank.Balance(p[1])}, {p[2]}: {bank.Balance(p[2])}");
                        break;
                    case "balance": Console.WriteLine($"{p[1]}: {bank.Balance(p[1])}"); break;
                }
            }
            catch (InsufficientFundsException e) { Console.WriteLine($"Error: insufficient funds in {e.AccountId} (short by {e.Shortfall})"); }
            catch (AccountNotFoundException e) { Console.WriteLine($"Error: no account {e.AccountId}"); }
            catch (InvalidAmountException e) { Console.WriteLine($"Error: invalid amount {e.Amount}"); }
            catch (BankException e) { Console.WriteLine($"Error: {e.Message}"); }
        }
        Console.WriteLine($"Total in bank: {bank.Total()}");
    }
}
