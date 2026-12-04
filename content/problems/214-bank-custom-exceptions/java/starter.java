import java.util.HashMap;
import java.util.Map;

class BankException extends Exception {
    public BankException(String message) {
        // TODO: pass the message to Exception's constructor
    }
}

class InsufficientFundsException extends BankException {
    // TODO: fields for the account ID and the shortfall

    public InsufficientFundsException(String accountId, int shortfall) {
        super("Insufficient funds in " + accountId);
        // TODO
    }

    public String getAccountId() {
        // TODO
        return "";
    }

    public int getShortfall() {
        // TODO
        return 0;
    }
}

class AccountNotFoundException extends BankException {
    // TODO

    public AccountNotFoundException(String accountId) {
        super("No account " + accountId);
        // TODO
    }

    public String getAccountId() {
        // TODO
        return "";
    }
}

class InvalidAmountException extends BankException {
    // TODO

    public InvalidAmountException(int amount) {
        super("Invalid amount " + amount);
        // TODO
    }

    public int getAmount() {
        // TODO
        return 0;
    }
}

public class Bank {
    private final Map<String, Integer> accounts = new HashMap<>();

    private int find(String id) throws AccountNotFoundException {
        // TODO: throw AccountNotFoundException if the account doesn't exist
        return 0;
    }

    public void open(String id, int initial) throws BankException {
        // TODO
    }

    public void deposit(String id, int amount) throws BankException {
        // TODO
    }

    public void withdraw(String id, int amount) throws BankException {
        // TODO
    }

    public void transfer(String from, String to, int amount) throws BankException {
        // TODO
    }

    public int balance(String id) throws BankException {
        // TODO
        return 0;
    }

    public int total() {
        // TODO
        return 0;
    }
}
