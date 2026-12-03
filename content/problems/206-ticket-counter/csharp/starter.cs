public class Ticket
{
    // TODO: a static field (shared by all tickets) that counts tickets issued

    public int Number { get; }
    public string Holder { get; }

    public Ticket(string holder)
    {
        // TODO: increase the shared counter and take its value as this ticket's number
        Holder = holder;
    }

    public static int IssuedCount
    {
        // TODO
        get { return 0; }
    }

    public static void ResetCounter()
    {
        // TODO
    }
}
