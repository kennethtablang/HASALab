public class Main {
    public static void main(String[] args) throws java.io.IOException {
        java.io.BufferedReader in = new java.io.BufferedReader(new java.io.InputStreamReader(System.in));
        int current = Integer.parseInt(in.readLine().trim());
        int n = Integer.parseInt(in.readLine().trim());
        for (int i = 0; i < n; i++) {
            String[] p = in.readLine().split("\\|");
            Book book = new Book(p[0], p[1], Integer.parseInt(p[2]));
            System.out.println(book.describe() + (book.isClassic(current) ? " [classic]" : ""));
        }
    }
}
