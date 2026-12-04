import java.util.HashMap;
import java.util.Map;

class BankException extends Exception {
    public BankException(String message) {
        super(message);
    }
}

class InsufficientFundsException extends BankException {
    private final String accountId;
    private final int shortfall;

    public InsufficientFundsException(String accountId, int shortfall) {
        super("Insufficient funds in " + accountId);
        this.accountId = accountId;
        this.shortfall = shortfall;
    }

    public String getAccountId() {
        return accountId;
    }

    public int getShortfall() {
        return shortfall;
    }
}

class AccountNotFoundException extends BankException {
    private final String accountId;

    public AccountNotFoundException(String accountId) {
        super("No account " + accountId);
        this.accountId = accountId;
    }

    public String getAccountId() {
        return accountId;
    }
}

class InvalidAmountException extends BankException {
    private final int amount;

    public InvalidAmountException(int amount) {
        super("Invalid amount " + amount);
        this.amount = amount;
    }

    public int getAmount() {
        return amount;
    }
}

public class Bank {
    private final Map<String, Integer> accounts = new HashMap<>();

    private int find(String id) throws AccountNotFoundException {
        Integer balance = accounts.get(id);
        if (balance == null) throw new AccountNotFoundException(id);
        return balance;
    }

    public void open(String id, int initial) throws BankException {
        if (initial < 0) throw new InvalidAmountException(initial);
        if (accounts.containsKey(id)) throw new BankException("Account " + id + " already exists");
        accounts.put(id, initial);
    }

    public void deposit(String id, int amount) throws BankException {
        if (amount <= 0) throw new InvalidAmountException(amount);
        accounts.put(id, find(id) + amount);
    }

    public void withdraw(String id, int amount) throws BankException {
        if (amount <= 0) throw new InvalidAmountException(amount);
        int balance = find(id);
        if (amount > balance) throw new InsufficientFundsException(id, amount - balance);
        accounts.put(id, balance - amount);
    }

    public void transfer(String from, String to, int amount) throws BankException {
        if (amount <= 0) throw new InvalidAmountException(amount);
        int balance = find(from);
        int target = find(to);
        if (from.equals(to)) throw new BankException("Cannot transfer to the same account");
        if (amount > balance) throw new InsufficientFundsException(from, amount - balance);
        accounts.put(from, balance - amount);
        accounts.put(to, target + amount);
    }

    public int balance(String id) throws BankException {
        return find(id);
    }

    public int total() {
        int total = 0;
        for (int b : accounts.values()) total += b;
        return total;
    }
}
