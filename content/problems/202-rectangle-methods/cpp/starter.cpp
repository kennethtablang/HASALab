class Rectangle {
    int width;
    int height;
public:
    Rectangle(int width, int height) : width(width), height(height) {}

    int getWidth() const { return width; }
    int getHeight() const { return height; }

    int area() const {
        // TODO
        return 0;
    }

    int perimeter() const {
        // TODO
        return 0;
    }

    bool isSquare() const {
        // TODO
        return false;
    }

    void scale(int factor) {
        // TODO: multiply both sides by factor
    }

    bool canFit(const Rectangle& other) const {
        // TODO
        return false;
    }
};
