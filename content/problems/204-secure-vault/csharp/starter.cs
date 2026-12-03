public class Vault
{
    public const int MaxAttempts = 3;

    // TODO: private fields: pin, balance, failed attempts, locked

    public Vault(string pin, int balance)
    {
        // TODO
    }

    private bool CheckPin(string pin)
    {
        // TODO
        return false;
    }

    public bool Deposit(int amount)
    {
        // TODO
        return false;
    }

    public string Withdraw(string pin, int amount)
    {
        // TODO
        return "";
    }

    public int GetBalance(string pin)
    {
        // TODO
        return -1;
    }

    public bool IsLocked()
    {
        // TODO
        return false;
    }
}
