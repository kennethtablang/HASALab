public class Main {
    public static void main(String[] args) throws java.io.IOException {
        java.io.BufferedReader in = new java.io.BufferedReader(new java.io.InputStreamReader(System.in));
        int q = Integer.parseInt(in.readLine().trim());
        Clock clock = new Clock();
        StringBuilder out = new StringBuilder();
        for (int i = 0; i < q; i++) {
            String[] p = in.readLine().split(" ");
            if (p[0].equals("tick")) clock.tick(Integer.parseInt(p[1]));
            else if (p.length == 1) clock = new Clock();
            else if (p.length == 3) clock = new Clock(Integer.parseInt(p[1]), Integer.parseInt(p[2]));
            else clock = new Clock(Integer.parseInt(p[1]), Integer.parseInt(p[2]), Integer.parseInt(p[3]));
            out.append(clock.format()).append('\n');
        }
        System.out.print(out);
    }
}
