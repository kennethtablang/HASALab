public class Main {
    public static void main(String[] args) throws java.io.IOException {
        java.io.BufferedReader in = new java.io.BufferedReader(new java.io.InputStreamReader(System.in));
        String[] size = in.readLine().split(" ");
        Rectangle r = new Rectangle(Integer.parseInt(size[0]), Integer.parseInt(size[1]));
        int q = Integer.parseInt(in.readLine().trim());
        for (int i = 0; i < q; i++) {
            String[] p = in.readLine().split(" ");
            switch (p[0]) {
                case "area" -> System.out.println(r.area());
                case "perimeter" -> System.out.println(r.perimeter());
                case "square" -> System.out.println(r.isSquare() ? "yes" : "no");
                case "scale" -> { r.scale(Integer.parseInt(p[1])); System.out.println(r.getWidth() + "x" + r.getHeight()); }
                case "fits" -> System.out.println(r.canFit(new Rectangle(Integer.parseInt(p[1]), Integer.parseInt(p[2]))) ? "yes" : "no");
            }
        }
    }
}
