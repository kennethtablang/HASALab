public class Product {
    private final String name;
    private int price;
    private int stock;

    public Product(String name, int price, int stock) {
        this.name = name.trim().isEmpty() ? "Unnamed" : name.trim();
        setPrice(price);
        setStock(stock);
    }

    public String getName() { return name; }
    public int getPrice() { return price; }
    public int getStock() { return stock; }

    public void setPrice(int price) {
        if (price >= 0) this.price = price;
    }

    public void setStock(int stock) {
        if (stock >= 0) this.stock = stock;
    }

    public void applyDiscount(int percent) {
        if (percent >= 1 && percent <= 90) price = price * (100 - percent) / 100;
    }

    public boolean sell(int qty) {
        if (qty <= 0 || qty > stock) return false;
        stock -= qty;
        return true;
    }
}
