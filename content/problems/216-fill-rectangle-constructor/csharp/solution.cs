var parts = Console.ReadLine()!.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
var r = new Rectangle(parts[0], parts[1]);
Console.WriteLine(r.Area());

class Rectangle
{
    private int width;
    private int height;

    public Rectangle(int width, int height)
    {
        this.width = width;
        this.height = height;
    }

    public int Area()
    {
        return width * height;
    }
}
