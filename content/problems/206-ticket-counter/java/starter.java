public class Ticket {
    // TODO: a static field (shared by all tickets) that counts tickets issued

    private final int number;
    private final String holder;

    public Ticket(String holder) {
        // TODO: increase the shared counter and take its value as this ticket's number
        this.number = 0;
        this.holder = holder;
    }

    public int getNumber() { return number; }
    public String getHolder() { return holder; }

    public static int issuedCount() {
        // TODO
        return 0;
    }

    public static void resetCounter() {
        // TODO
    }
}
