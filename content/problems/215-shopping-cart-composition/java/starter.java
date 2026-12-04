import java.util.ArrayList;
import java.util.List;

class Product {
    private final String code;
    private final String name;
    private final int price;
    public Product(String code, String name, int price) { this.code = code; this.name = name; this.price = price; }
    public String getCode() { return code; }
    public String getName() { return name; }
    public int getPrice() { return price; }
}

class Coupon {
    private final String code;
    private final int percent;
    private final int minTotal;
    public Coupon(String code, int percent, int minTotal) { this.code = code; this.percent = percent; this.minTotal = minTotal; }
    public String getCode() { return code; }
    public int getPercent() { return percent; }
    public int getMinTotal() { return minTotal; }
}

class CartItem {
    private final Product product;
    private int quantity;

    public CartItem(Product product, int quantity) {
        this.product = product;
        // TODO
    }

    public Product getProduct() { return product; }
    public int getQuantity() { return quantity; }

    public void addQuantity(int n) {
        // TODO
    }

    public int subtotal() {
        // TODO
        return 0;
    }
}

public class Cart {
    // TODO: the cart owns a list of CartItems, and may have a coupon

    // TODO: (a private helper that finds the line for a product code may help)

    public void add(Product product, int qty) {
        // TODO
    }

    public int remove(String code, int qty) {
        // TODO
        return 0;
    }

    public boolean applyCoupon(Coupon coupon) {
        // TODO
        return false;
    }

    public int subtotal() {
        // TODO
        return 0;
    }

    public int discount() {
        // TODO
        return 0;
    }

    public int total() {
        // TODO
        return 0;
    }

    public int itemCount() {
        // TODO
        return 0;
    }

    public String receipt() {
        // TODO
        return "";
    }
}
