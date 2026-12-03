public class Product {
    private final String name;
    private int price;
    private int stock;

    public Product(String name, int price, int stock) {
        // TODO: a blank name becomes "Unnamed"; use setPrice and setStock
        this.name = name;
    }

    public String getName() { return name; }
    public int getPrice() { return price; }
    public int getStock() { return stock; }

    public void setPrice(int price) {
        // TODO: ignore negative values
    }

    public void setStock(int stock) {
        // TODO: ignore negative values
    }

    public void applyDiscount(int percent) {
        // TODO
    }

    public boolean sell(int qty) {
        // TODO
        return false;
    }
}
