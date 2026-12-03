public class Main {
    public static void main(String[] args) throws java.io.IOException {
        java.io.BufferedReader in = new java.io.BufferedReader(new java.io.InputStreamReader(System.in));
        int n = Integer.parseInt(in.readLine().trim());
        java.util.List<Payable> payables = new java.util.ArrayList<>();
        java.util.List<Discountable> discountables = new java.util.ArrayList<>();
        for (int i = 0; i < n; i++) {
            String[] f = in.readLine().split("\\|");
            if (f[0].equals("invoice")) {
                Invoice x = new Invoice(f[1], Integer.parseInt(f[2]), Integer.parseInt(f[3]));
                payables.add(x);
                discountables.add(x);
            } else if (f[0].equals("salary")) {
                payables.add(new Salary(f[1], Integer.parseInt(f[2])));
            } else {
                Subscription x = new Subscription(f[1], Integer.parseInt(f[2]), Integer.parseInt(f[3]));
                payables.add(x);
                discountables.add(x);
            }
        }
        int q = Integer.parseInt(in.readLine().trim());
        for (int i = 0; i < q; i++) {
            String[] p = in.readLine().split(" ");
            switch (p[0]) {
                case "discount" -> {
                    int accepted = 0;
                    for (Discountable d : discountables) if (d.applyDiscount(Integer.parseInt(p[1]))) accepted++;
                    System.out.println("Discount " + p[1] + "% accepted by " + accepted + " item(s)");
                }
                case "total" -> {
                    long total = 0;
                    for (Payable x : payables) total += x.amountDue();
                    System.out.println("Total due: " + total);
                }
                case "list" -> { for (Payable x : payables) System.out.println(x.describe()); }
                case "largest" -> {
                    Payable best = payables.get(0);
                    for (Payable x : payables) if (x.amountDue() > best.amountDue()) best = x;
                    System.out.println("Largest: " + best.describe());
                }
            }
        }
    }
}
