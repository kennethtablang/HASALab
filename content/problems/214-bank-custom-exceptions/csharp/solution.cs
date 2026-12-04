public class BankException : Exception
{
    public BankException(string message) : base(message) { }
}

public class InsufficientFundsException : BankException
{
    public string AccountId { get; }
    public int Shortfall { get; }

    public InsufficientFundsException(string accountId, int shortfall) : base($"Insufficient funds in {accountId}")
    {
        AccountId = accountId;
        Shortfall = shortfall;
    }
}

public class AccountNotFoundException : BankException
{
    public string AccountId { get; }

    public AccountNotFoundException(string accountId) : base($"No account {accountId}")
    {
        AccountId = accountId;
    }
}

public class InvalidAmountException : BankException
{
    public int Amount { get; }

    public InvalidAmountException(int amount) : base($"Invalid amount {amount}")
    {
        Amount = amount;
    }
}

public class Bank
{
    private readonly Dictionary<string, int> accounts = new();

    private int Find(string id)
    {
        if (!accounts.TryGetValue(id, out int balance)) throw new AccountNotFoundException(id);
        return balance;
    }

    public void Open(string id, int initial)
    {
        if (initial < 0) throw new InvalidAmountException(initial);
        if (accounts.ContainsKey(id)) throw new BankException($"Account {id} already exists");
        accounts[id] = initial;
    }

    public void Deposit(string id, int amount)
    {
        if (amount <= 0) throw new InvalidAmountException(amount);
        accounts[id] = Find(id) + amount;
    }

    public void Withdraw(string id, int amount)
    {
        if (amount <= 0) throw new InvalidAmountException(amount);
        int balance = Find(id);
        if (amount > balance) throw new InsufficientFundsException(id, amount - balance);
        accounts[id] = balance - amount;
    }

    public void Transfer(string from, string to, int amount)
    {
        if (amount <= 0) throw new InvalidAmountException(amount);
        int balance = Find(from);
        Find(to);
        if (from == to) throw new BankException("Cannot transfer to the same account");
        if (amount > balance) throw new InsufficientFundsException(from, amount - balance);
        accounts[from] -= amount;
        accounts[to] += amount;
    }

    public int Balance(string id)
    {
        return Find(id);
    }

    public int Total()
    {
        return accounts.Values.Sum();
    }
}
