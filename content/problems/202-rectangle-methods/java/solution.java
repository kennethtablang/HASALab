public class Rectangle {
    private int width;
    private int height;

    public Rectangle(int width, int height) {
        this.width = width;
        this.height = height;
    }

    public int getWidth() { return width; }
    public int getHeight() { return height; }

    public int area() {
        return width * height;
    }

    public int perimeter() {
        return 2 * (width + height);
    }

    public boolean isSquare() {
        return width == height;
    }

    public void scale(int factor) {
        width *= factor;
        height *= factor;
    }

    public boolean canFit(Rectangle other) {
        return (width <= other.width && height <= other.height)
            || (width <= other.height && height <= other.width);
    }
}
