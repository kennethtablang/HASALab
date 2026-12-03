public class Main {
    public static void main(String[] args) throws java.io.IOException {
        java.io.BufferedReader in = new java.io.BufferedReader(new java.io.InputStreamReader(System.in));
        System.out.println("Vehicle is abstract: " + (java.lang.reflect.Modifier.isAbstract(Vehicle.class.getModifiers()) ? "yes" : "no"));
        int n = Integer.parseInt(in.readLine().trim());
        java.util.List<Vehicle> fleet = new java.util.ArrayList<>();
        java.util.Map<String, Vehicle> byPlate = new java.util.HashMap<>();
        for (int i = 0; i < n; i++) {
            String[] f = in.readLine().split("\\|");
            Vehicle v = switch (f[0]) {
                case "car" -> new Car(f[1], Integer.parseInt(f[2]), Integer.parseInt(f[3]));
                case "motorcycle" -> new Motorcycle(f[1], Integer.parseInt(f[2]));
                default -> new Truck(f[1], Integer.parseInt(f[2]), Integer.parseInt(f[3]));
            };
            fleet.add(v);
            byPlate.put(f[1], v);
        }
        int q = Integer.parseInt(in.readLine().trim());
        for (int i = 0; i < q; i++) {
            String[] p = in.readLine().split(" ");
            switch (p[0]) {
                case "quote" -> System.out.println(byPlate.get(p[1]).quote(Integer.parseInt(p[2])));
                case "rent" -> System.out.println(byPlate.get(p[1]).rent() ? "Rented " + p[1] : p[1] + " is not available");
                case "return" -> System.out.println(byPlate.get(p[1]).giveBack() ? "Returned " + p[1] : p[1] + " was not rented");
                case "available" -> {
                    java.util.List<String> free = new java.util.ArrayList<>();
                    for (Vehicle v : fleet) if (v.isAvailable()) free.add(v.getPlate());
                    System.out.println("Available: " + (free.isEmpty() ? "none" : String.join(", ", free)));
                }
                case "cheapest" -> {
                    int days = Integer.parseInt(p[1]);
                    Vehicle best = null;
                    for (Vehicle v : fleet)
                        if (v.isAvailable() && (best == null || v.rentalCost(days) < best.rentalCost(days))) best = v;
                    System.out.println("Cheapest: " + (best == null ? "none" : best.quote(days)));
                }
            }
        }
    }
}
