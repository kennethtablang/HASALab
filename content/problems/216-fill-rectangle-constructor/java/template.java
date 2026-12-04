import java.util.Scanner;

class Rectangle {
    private int width;
    private int height;

    Rectangle(int width, int height) {
        {{blank:1}}
        {{blank:2}}
    }

    int area() {
        return {{blank:3}};
    }
}

public class Main {
    public static void main(String[] args) {
        Scanner sc = new Scanner(System.in);
        Rectangle r = new Rectangle(sc.nextInt(), sc.nextInt());
        System.out.println(r.area());
    }
}
