public class Employee {
    private final String name;

    public Employee(String name) { this.name = name; }

    public String getName() { return name; }
    public int pay() { return 0; }
    public String title() { return "Volunteer"; }
    public final String describe() { return name + " (" + title() + "): " + pay(); }
}

class SalariedEmployee extends Employee {
    private final int monthlySalary;

    public SalariedEmployee(String name, int monthlySalary) {
        super(name);
        this.monthlySalary = monthlySalary;
    }

    @Override
    public int pay() { return monthlySalary; }

    @Override
    public String title() { return "Salaried"; }
}

class HourlyEmployee extends Employee {
    private final int hourlyRate;
    private final int hours;

    public HourlyEmployee(String name, int hourlyRate, int hours) {
        super(name);
        this.hourlyRate = hourlyRate;
        this.hours = hours;
    }

    @Override
    public int pay() { return hourlyRate * hours + Math.max(0, hours - 160) * hourlyRate / 2; }

    @Override
    public String title() { return "Hourly"; }
}

class CommissionEmployee extends Employee {
    private final int basePay;
    private final int sales;
    private final int percent;

    public CommissionEmployee(String name, int basePay, int sales, int percent) {
        super(name);
        this.basePay = basePay;
        this.sales = sales;
        this.percent = percent;
    }

    @Override
    public int pay() { return basePay + (int) ((long) sales * percent / 100); }

    @Override
    public String title() { return "Commission"; }
}
