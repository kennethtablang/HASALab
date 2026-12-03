class Rectangle:
    def __init__(self, width, height):
        self.width = width
        self.height = height

    def area(self):
        return self.width * self.height

    def perimeter(self):
        return 2 * (self.width + self.height)

    def is_square(self):
        return self.width == self.height

    def scale(self, factor):
        self.width *= factor
        self.height *= factor

    def can_fit(self, other):
        return ((self.width <= other.width and self.height <= other.height)
                or (self.width <= other.height and self.height <= other.width))
