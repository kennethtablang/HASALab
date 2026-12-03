public class Main {
    public static void main(String[] args) throws java.io.IOException {
        java.io.BufferedReader in = new java.io.BufferedReader(new java.io.InputStreamReader(System.in));
        int n = Integer.parseInt(in.readLine().trim());
        java.util.List<Employee> staff = new java.util.ArrayList<>();
        for (int i = 0; i < n; i++) {
            String[] f = in.readLine().split("\\|");
            staff.add(switch (f[0]) {
                case "salaried" -> new SalariedEmployee(f[1], Integer.parseInt(f[2]));
                case "hourly" -> new HourlyEmployee(f[1], Integer.parseInt(f[2]), Integer.parseInt(f[3]));
                case "commission" -> new CommissionEmployee(f[1], Integer.parseInt(f[2]), Integer.parseInt(f[3]), Integer.parseInt(f[4]));
                default -> new Employee(f[1]);
            });
        }
        Employee best = staff.get(0);
        long total = 0;
        for (Employee e : staff) {
            System.out.println(e.describe());
            total += e.pay();
            if (e.pay() > best.pay()) best = e;
        }
        System.out.println("Total payroll: " + total);
        System.out.println("Highest paid: " + best.describe());
    }
}
