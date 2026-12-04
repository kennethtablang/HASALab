public class BankException : Exception
{
    public BankException(string message) : base(message) { }
}

public class InsufficientFundsException : BankException
{
    // TODO: properties AccountId and Shortfall, set in the constructor
    public string AccountId => "";
    public int Shortfall => 0;

    public InsufficientFundsException(string accountId, int shortfall) : base($"Insufficient funds in {accountId}")
    {
        // TODO
    }
}

public class AccountNotFoundException : BankException
{
    // TODO
    public string AccountId => "";

    public AccountNotFoundException(string accountId) : base($"No account {accountId}")
    {
        // TODO
    }
}

public class InvalidAmountException : BankException
{
    // TODO
    public int Amount => 0;

    public InvalidAmountException(int amount) : base($"Invalid amount {amount}")
    {
        // TODO
    }
}

public class Bank
{
    private readonly Dictionary<string, int> accounts = new();

    private int Find(string id)
    {
        // TODO: throw AccountNotFoundException if the account doesn't exist
        return 0;
    }

    public void Open(string id, int initial)
    {
        // TODO
    }

    public void Deposit(string id, int amount)
    {
        // TODO
    }

    public void Withdraw(string id, int amount)
    {
        // TODO
    }

    public void Transfer(string from, string to, int amount)
    {
        // TODO
    }

    public int Balance(string id)
    {
        // TODO
        return 0;
    }

    public int Total()
    {
        // TODO
        return 0;
    }
}
