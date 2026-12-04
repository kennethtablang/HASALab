class Rectangle:
    def __init__(self, width, height):
        self.width = width
        self.height = height

    def area(self):
        return self.width * self.height


w, h = map(int, input().split())
r = Rectangle(w, h)
print(r.area())
