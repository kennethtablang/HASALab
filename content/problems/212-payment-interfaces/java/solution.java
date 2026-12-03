interface Payable {
    int amountDue();
    String describe();
}

interface Discountable {
    boolean applyDiscount(int percent);
}

public class Invoice implements Payable, Discountable {
    private final String id;
    private final int quantity;
    private final int unitPrice;
    private int discount = 0;

    public Invoice(String id, int quantity, int unitPrice) {
        this.id = id;
        this.quantity = quantity;
        this.unitPrice = unitPrice;
    }

    @Override
    public int amountDue() {
        return quantity * unitPrice * (100 - discount) / 100;
    }

    @Override
    public String describe() {
        return "Invoice " + id + ": " + amountDue();
    }

    @Override
    public boolean applyDiscount(int percent) {
        if (percent < 1 || percent > 50) return false;
        discount = percent;
        return true;
    }
}

class Salary implements Payable {
    private final String employee;
    private final int monthly;

    public Salary(String employee, int monthly) {
        this.employee = employee;
        this.monthly = monthly;
    }

    @Override
    public int amountDue() {
        return monthly - monthly * 12 / 100;
    }

    @Override
    public String describe() {
        return "Salary for " + employee + ": " + amountDue();
    }
}

class Subscription implements Payable, Discountable {
    private final String service;
    private final int monthlyFee;
    private final int months;
    private int discount = 0;

    public Subscription(String service, int monthlyFee, int months) {
        this.service = service;
        this.monthlyFee = monthlyFee;
        this.months = months;
    }

    @Override
    public int amountDue() {
        return monthlyFee * months * (100 - discount) / 100;
    }

    @Override
    public String describe() {
        return "Subscription " + service + " x" + months + ": " + amountDue();
    }

    @Override
    public boolean applyDiscount(int percent) {
        if (percent < 1 || percent > 50) return false;
        discount = percent;
        return true;
    }
}
