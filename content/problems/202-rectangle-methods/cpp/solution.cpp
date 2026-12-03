class Rectangle {
    int width;
    int height;
public:
    Rectangle(int width, int height) : width(width), height(height) {}

    int getWidth() const { return width; }
    int getHeight() const { return height; }

    int area() const {
        return width * height;
    }

    int perimeter() const {
        return 2 * (width + height);
    }

    bool isSquare() const {
        return width == height;
    }

    void scale(int factor) {
        width *= factor;
        height *= factor;
    }

    bool canFit(const Rectangle& other) const {
        return (width <= other.width && height <= other.height)
            || (width <= other.height && height <= other.width);
    }
};
