public class Main {
    public static void main(String[] args) throws java.io.IOException {
        java.io.BufferedReader in = new java.io.BufferedReader(new java.io.InputStreamReader(System.in));
        int n = Integer.parseInt(in.readLine().trim());
        java.util.List<Notification> items = new java.util.ArrayList<>();
        for (int i = 0; i < n; i++) {
            String[] f = in.readLine().split("\\|");
            items.add(switch (f[0]) {
                case "email" -> new EmailNotification(f[1], f[2]);
                case "sms" -> new SmsNotification(f[1], f[2]);
                case "urgent" -> new UrgentSms(f[1], f[2]);
                default -> new Notification(f[1], f[2]);
            });
        }
        int total = 0;
        for (Notification item : items) {
            System.out.println(item.send() + " (cost " + item.cost() + ")");
            total += item.cost();
        }
        System.out.println("Total cost: " + total);
    }
}
