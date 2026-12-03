public class Rectangle
{
    public int Width { get; private set; }
    public int Height { get; private set; }

    public Rectangle(int width, int height)
    {
        Width = width;
        Height = height;
    }

    public int Area()
    {
        // TODO
        return 0;
    }

    public int Perimeter()
    {
        // TODO
        return 0;
    }

    public bool IsSquare()
    {
        // TODO
        return false;
    }

    public void Scale(int factor)
    {
        // TODO: multiply both sides by factor
    }

    public bool CanFit(Rectangle other)
    {
        // TODO
        return false;
    }
}
