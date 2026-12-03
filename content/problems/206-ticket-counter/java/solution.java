public class Ticket {
    private static int count = 0;

    private final int number;
    private final String holder;

    public Ticket(String holder) {
        count++;
        this.number = count;
        this.holder = holder;
    }

    public int getNumber() { return number; }
    public String getHolder() { return holder; }

    public static int issuedCount() {
        return count;
    }

    public static void resetCounter() {
        count = 0;
    }
}
