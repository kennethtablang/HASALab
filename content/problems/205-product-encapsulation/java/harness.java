public class Main {
    public static void main(String[] args) throws java.io.IOException {
        java.io.BufferedReader in = new java.io.BufferedReader(new java.io.InputStreamReader(System.in));
        String[] f = in.readLine().split("\\|", -1);
        Product p = new Product(f[0], Integer.parseInt(f[1]), Integer.parseInt(f[2]));
        int q = Integer.parseInt(in.readLine().trim());
        for (int i = 0; i < q; i++) {
            String[] c = in.readLine().split(" ");
            switch (c[0]) {
                case "price" -> p.setPrice(Integer.parseInt(c[1]));
                case "stock" -> p.setStock(Integer.parseInt(c[1]));
                case "discount" -> p.applyDiscount(Integer.parseInt(c[1]));
                case "sell" -> System.out.println((p.sell(Integer.parseInt(c[1])) ? "Sold " : "Cannot sell ") + c[1]);
                case "show" -> System.out.println(p.getName() + ": price " + p.getPrice() + ", stock " + p.getStock());
            }
        }
    }
}
