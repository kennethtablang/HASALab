#include <iostream>
using namespace std;

class Rectangle {
    int width;
    int height;

public:
    Rectangle(int width, int height) {
        {{blank:1}}
        {{blank:2}}
    }

    int area() const {
        return {{blank:3}};
    }
};

int main() {
    int w, h;
    cin >> w >> h;
    Rectangle r(w, h);
    cout << r.area() << endl;
    return 0;
}
