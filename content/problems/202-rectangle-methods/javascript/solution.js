class Rectangle {
    constructor(width, height) {
        this.width = width;
        this.height = height;
    }

    area() {
        return this.width * this.height;
    }

    perimeter() {
        return 2 * (this.width + this.height);
    }

    isSquare() {
        return this.width === this.height;
    }

    scale(factor) {
        this.width *= factor;
        this.height *= factor;
    }

    canFit(other) {
        return (this.width <= other.width && this.height <= other.height)
            || (this.width <= other.height && this.height <= other.width);
    }
}
