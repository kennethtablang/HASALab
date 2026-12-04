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
        this.quantity = quantity;
    }

    public Product getProduct() { return product; }
    public int getQuantity() { return quantity; }

    public void addQuantity(int n) {
        quantity += n;
    }

    public int subtotal() {
        return product.getPrice() * quantity;
    }
}

public class Cart {
    private final List<CartItem> items = new ArrayList<>();
    private Coupon coupon;

    private CartItem find(String code) {
        for (CartItem item : items) if (item.getProduct().getCode().equals(code)) return item;
        return null;
    }

    public void add(Product product, int qty) {
        CartItem item = find(product.getCode());
        if (item != null) item.addQuantity(qty);
        else items.add(new CartItem(product, qty));
    }

    public int remove(String code, int qty) {
        CartItem item = find(code);
        if (item == null) return 0;
        int removed = Math.min(qty, item.getQuantity());
        item.addQuantity(-removed);
        if (item.getQuantity() == 0) items.remove(item);
        return removed;
    }

    public boolean applyCoupon(Coupon coupon) {
        if (subtotal() < coupon.getMinTotal()) return false;
        this.coupon = coupon;
        return true;
    }

    public int subtotal() {
        int sum = 0;
        for (CartItem item : items) sum += item.subtotal();
        return sum;
    }

    public int discount() {
        if (coupon == null || subtotal() < coupon.getMinTotal()) return 0;
        return subtotal() * coupon.getPercent() / 100;
    }

    public int total() {
        return subtotal() - discount();
    }

    public int itemCount() {
        int count = 0;
        for (CartItem item : items) count += item.getQuantity();
        return count;
    }

    public String receipt() {
        if (items.isEmpty()) return "Cart is empty";
        StringBuilder sb = new StringBuilder();
        for (CartItem i : items)
            sb.append(i.getQuantity()).append(" x ").append(i.getProduct().getName()).append(" @ ")
              .append(i.getProduct().getPrice()).append(" = ").append(i.subtotal()).append('\n');
        sb.append("Subtotal: ").append(subtotal()).append('\n');
        if (discount() > 0) sb.append("Coupon ").append(coupon.getCode()).append(": -").append(discount()).append('\n');
        sb.append("Total: ").append(total());
        return sb.toString();
    }
}
