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
        return Width * Height;
    }

    public int Perimeter()
    {
        return 2 * (Width + Height);
    }

    public bool IsSquare()
    {
        return Width == Height;
    }

    public void Scale(int factor)
    {
        Width *= factor;
        Height *= factor;
    }

    public bool CanFit(Rectangle other)
    {
        return (Width <= other.Width && Height <= other.Height)
            || (Width <= other.Height && Height <= other.Width);
    }
}
