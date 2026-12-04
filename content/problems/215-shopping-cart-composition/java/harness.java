public class Main {
    public static void main(String[] args) throws java.io.IOException {
        java.io.BufferedReader in = new java.io.BufferedReader(new java.io.InputStreamReader(System.in));
        java.util.Map<String, Product> products = new java.util.HashMap<>();
        java.util.Map<String, Coupon> coupons = new java.util.HashMap<>();
        int p = Integer.parseInt(in.readLine().trim());
        for (int i = 0; i < p; i++) {
            String[] f = in.readLine().split("\\|");
            products.put(f[0], new Product(f[0], f[1], Integer.parseInt(f[2])));
        }
        int c = Integer.parseInt(in.readLine().trim());
        for (int i = 0; i < c; i++) {
            String[] f = in.readLine().split("\\|");
            coupons.put(f[0], new Coupon(f[0], Integer.parseInt(f[1]), Integer.parseInt(f[2])));
        }
        Cart cart = new Cart();
        int q = Integer.parseInt(in.readLine().trim());
        for (int i = 0; i < q; i++) {
            String[] a = in.readLine().split(" ");
            switch (a[0]) {
                case "add" -> { cart.add(products.get(a[1]), Integer.parseInt(a[2])); System.out.println("Added " + a[2] + " x " + products.get(a[1]).getName()); }
                case "remove" -> {
                    int removed = cart.remove(a[1], Integer.parseInt(a[2]));
                    System.out.println(removed > 0 ? "Removed " + removed + " x " + products.get(a[1]).getName() : a[1] + " is not in the cart");
                }
                case "coupon" -> {
                    Coupon coupon = coupons.get(a[1]);
                    System.out.println(cart.applyCoupon(coupon) ? "Coupon " + coupon.getCode() + " applied" : "Coupon " + coupon.getCode() + " needs at least " + coupon.getMinTotal());
                }
                case "count" -> System.out.println("Items: " + cart.itemCount());
                case "receipt" -> System.out.println(cart.receipt());
            }
        }
    }
}
