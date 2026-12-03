#include <iostream>
#include <string>

int main() {
    int w, h, q;
    std::cin >> w >> h >> q;
    Rectangle r(w, h);
    for (int i = 0; i < q; i++) {
        std::string cmd;
        std::cin >> cmd;
        if (cmd == "area") std::cout << r.area() << "\n";
        else if (cmd == "perimeter") std::cout << r.perimeter() << "\n";
        else if (cmd == "square") std::cout << (r.isSquare() ? "yes" : "no") << "\n";
        else if (cmd == "scale") { int k; std::cin >> k; r.scale(k); std::cout << r.getWidth() << "x" << r.getHeight() << "\n"; }
        else if (cmd == "fits") { int a, b; std::cin >> a >> b; std::cout << (r.canFit(Rectangle(a, b)) ? "yes" : "no") << "\n"; }
    }
}
