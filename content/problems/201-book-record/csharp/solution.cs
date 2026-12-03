public class Book
{
    private readonly string title;
    private readonly string author;
    private readonly int year;

    public Book(string title, string author, int year)
    {
        this.title = title;
        this.author = author;
        this.year = year;
    }

    public string Describe()
    {
        return $"{title} by {author} ({year})";
    }

    public bool IsClassic(int currentYear)
    {
        return currentYear - year >= 50;
    }
}
