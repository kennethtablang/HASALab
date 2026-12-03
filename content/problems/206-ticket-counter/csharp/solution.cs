public class Ticket
{
    private static int count;

    public int Number { get; }
    public string Holder { get; }

    public Ticket(string holder)
    {
        count++;
        Number = count;
        Holder = holder;
    }

    public static int IssuedCount
    {
        get { return count; }
    }

    public static void ResetCounter()
    {
        count = 0;
    }
}
