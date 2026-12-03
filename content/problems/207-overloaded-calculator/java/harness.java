public class Main {
    static int[] ints(String[] p, int from, int n) {
        int[] a = new int[n];
        for (int i = 0; i < n; i++) a[i] = Integer.parseInt(p[from + i]);
        return a;
    }

    public static void main(String[] args) throws java.io.IOException {
        java.io.BufferedReader in = new java.io.BufferedReader(new java.io.InputStreamReader(System.in));
        Calculator calc = new Calculator();
        int q = Integer.parseInt(in.readLine().trim());
        for (int i = 0; i < q; i++) {
            String line = in.readLine();
            String[] p = line.split(" ", -1);
            if (p[0].equals("add") && p.length == 3) System.out.println(calc.add(Integer.parseInt(p[1]), Integer.parseInt(p[2])));
            else if (p[0].equals("add")) System.out.println(calc.add(Integer.parseInt(p[1]), Integer.parseInt(p[2]), Integer.parseInt(p[3])));
            else if (p[0].equals("join")) System.out.println(calc.add(p[1], p[2]));
            else if (p[0].equals("sum")) System.out.println(calc.add(ints(p, 2, Integer.parseInt(p[1]))));
            else if (p[1].equals("int")) System.out.println(calc.describe(Integer.parseInt(p[2])));
            else if (p[1].equals("text")) System.out.println(calc.describe(line.substring("describe text ".length())));
            else System.out.println(calc.describe(ints(p, 3, Integer.parseInt(p[2]))));
        }
    }
}
