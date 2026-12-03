public class Vault {
    public static final int MAX_ATTEMPTS = 3;

    // TODO: private fields: pin, balance, failed attempts, locked

    public Vault(String pin, int balance) {
        // TODO
    }

    private boolean checkPin(String pin) {
        // TODO
        return false;
    }

    public boolean deposit(int amount) {
        // TODO
        return false;
    }

    public String withdraw(String pin, int amount) {
        // TODO
        return "";
    }

    public int getBalance(String pin) {
        // TODO
        return -1;
    }

    public boolean isLocked() {
        // TODO
        return false;
    }
}
