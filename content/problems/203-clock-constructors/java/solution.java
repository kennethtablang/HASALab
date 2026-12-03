public class Clock {
    private int total;

    public Clock() {
        this(0, 0, 0);
    }

    public Clock(int hours, int minutes) {
        this(hours, minutes, 0);
    }

    public Clock(int hours, int minutes, int seconds) {
        total = (hours * 3600 + minutes * 60 + seconds) % 86400;
    }

    public void tick(int seconds) {
        total = (total + seconds) % 86400;
    }

    public String format() {
        return String.format("%02d:%02d:%02d", total / 3600, total % 3600 / 60, total % 60);
    }
}
