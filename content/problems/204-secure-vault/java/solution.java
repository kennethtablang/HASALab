public class Vault {
    public static final int MAX_ATTEMPTS = 3;

    private final String pin;
    private int balance;
    private int failed;
    private boolean locked;

    public Vault(String pin, int balance) {
        this.pin = pin;
        this.balance = balance;
    }

    private boolean checkPin(String pin) {
        if (locked) return false;
        if (pin.equals(this.pin)) {
            failed = 0;
            return true;
        }
        failed++;
        if (failed >= MAX_ATTEMPTS) locked = true;
        return false;
    }

    public boolean deposit(int amount) {
        if (amount <= 0) return false;
        balance += amount;
        return true;
    }

    public String withdraw(String pin, int amount) {
        if (locked) return "LOCKED";
        if (!checkPin(pin)) return "WRONG PIN";
        if (amount <= 0) return "INVALID";
        if (amount > balance) return "INSUFFICIENT";
        balance -= amount;
        return "OK";
    }

    public int getBalance(String pin) {
        return checkPin(pin) ? balance : -1;
    }

    public boolean isLocked() {
        return locked;
    }
}
