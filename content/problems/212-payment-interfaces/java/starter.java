interface Payable {
    int amountDue();
    String describe();
}

interface Discountable {
    boolean applyDiscount(int percent);
}

public class Invoice implements Payable, Discountable {
    // TODO: fields, and the constructor body

    public Invoice(String id, int quantity, int unitPrice) {
        // TODO
    }

    @Override
    public int amountDue() {
        // TODO
        return 0;
    }

    @Override
    public String describe() {
        // TODO
        return "";
    }

    @Override
    public boolean applyDiscount(int percent) {
        // TODO
        return false;
    }
}

class Salary implements Payable {
    // TODO: fields, and the constructor body

    public Salary(String employee, int monthly) {
        // TODO
    }

    @Override
    public int amountDue() {
        // TODO
        return 0;
    }

    @Override
    public String describe() {
        // TODO
        return "";
    }
}

class Subscription implements Payable, Discountable {
    // TODO: fields, and the constructor body

    public Subscription(String service, int monthlyFee, int months) {
        // TODO
    }

    @Override
    public int amountDue() {
        // TODO
        return 0;
    }

    @Override
    public String describe() {
        // TODO
        return "";
    }

    @Override
    public boolean applyDiscount(int percent) {
        // TODO
        return false;
    }
}
