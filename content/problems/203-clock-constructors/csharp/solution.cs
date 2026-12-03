public class Clock
{
    private int total;

    public Clock() : this(0, 0, 0) { }

    public Clock(int hours, int minutes) : this(hours, minutes, 0) { }

    public Clock(int hours, int minutes, int seconds)
    {
        total = (hours * 3600 + minutes * 60 + seconds) % 86400;
    }

    public void Tick(int seconds)
    {
        total = (total + seconds) % 86400;
    }

    public string Format()
    {
        return $"{total / 3600:D2}:{total % 3600 / 60:D2}:{total % 60:D2}";
    }
}
