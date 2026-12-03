public class Calculator {
    public int add(int a, int b) {
        return a + b;
    }

    public int add(int a, int b, int c) {
        return a + b + c;
    }

    public String add(String a, String b) {
        return a + b;
    }

    public int add(int[] values) {
        int total = 0;
        for (int v : values) total += v;
        return total;
    }

    public String describe(int x) {
        return "integer " + x;
    }

    public String describe(String s) {
        return "text \"" + s + "\" (" + s.length() + " chars)";
    }

    public String describe(int[] values) {
        return "list of " + values.length + " numbers, total " + add(values);
    }
}
