#include <iostream>
using namespace std;

class Rectangle {
    int width;
    int height;

public:
    Rectangle(int width, int height) {
        this->width = width;
        this->height = height;
    }

    int area() const {
        return width * height;
    }
};

int main() {
    int w, h;
    cin >> w >> h;
    Rectangle r(w, h);
    cout << r.area() << endl;
    return 0;
}
