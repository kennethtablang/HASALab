public class Main {
    public static void main(String[] args) throws java.io.IOException {
        java.io.BufferedReader in = new java.io.BufferedReader(new java.io.InputStreamReader(System.in));
        int q = Integer.parseInt(in.readLine().trim());
        java.util.List<Ticket> tickets = new java.util.ArrayList<>();
        for (int i = 0; i < q; i++) {
            String line = in.readLine();
            int space = line.indexOf(' ');
            String word = space < 0 ? line : line.substring(0, space);
            String rest = space < 0 ? "" : line.substring(space + 1);
            switch (word) {
                case "new" -> {
                    Ticket t = new Ticket(rest);
                    tickets.add(t);
                    System.out.println("Ticket #" + t.getNumber() + " issued to " + rest);
                }
                case "count" -> System.out.println("Issued: " + Ticket.issuedCount());
                case "reset" -> { Ticket.resetCounter(); System.out.println("Counter reset"); }
                case "info" -> {
                    Ticket t = tickets.get(Integer.parseInt(rest) - 1);
                    System.out.println("Ticket #" + t.getNumber() + " belongs to " + t.getHolder());
                }
            }
        }
    }
}
