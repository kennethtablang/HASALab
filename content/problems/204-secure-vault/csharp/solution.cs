public class Vault
{
    public const int MaxAttempts = 3;

    private readonly string pin;
    private int balance;
    private int failed;
    private bool locked;

    public Vault(string pin, int balance)
    {
        this.pin = pin;
        this.balance = balance;
    }

    private bool CheckPin(string pin)
    {
        if (locked) return false;
        if (pin == this.pin)
        {
            failed = 0;
            return true;
        }
        failed++;
        if (failed >= MaxAttempts) locked = true;
        return false;
    }

    public bool Deposit(int amount)
    {
        if (amount <= 0) return false;
        balance += amount;
        return true;
    }

    public string Withdraw(string pin, int amount)
    {
        if (locked) return "LOCKED";
        if (!CheckPin(pin)) return "WRONG PIN";
        if (amount <= 0) return "INVALID";
        if (amount > balance) return "INSUFFICIENT";
        balance -= amount;
        return "OK";
    }

    public int GetBalance(string pin)
    {
        return CheckPin(pin) ? balance : -1;
    }

    public bool IsLocked()
    {
        return locked;
    }
}
