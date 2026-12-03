public class Main {
    public static void main(String[] args) throws java.io.IOException {
        java.io.BufferedReader in = new java.io.BufferedReader(new java.io.InputStreamReader(System.in));
        String[] first = in.readLine().split(" ");
        Vault vault = new Vault(first[0], Integer.parseInt(first[1]));
        int q = Integer.parseInt(in.readLine().trim());
        for (int i = 0; i < q; i++) {
            String[] p = in.readLine().split(" ");
            switch (p[0]) {
                case "deposit" -> System.out.println(vault.deposit(Integer.parseInt(p[1])) ? "OK" : "INVALID");
                case "withdraw" -> System.out.println(vault.withdraw(p[1], Integer.parseInt(p[2])));
                case "balance" -> { int b = vault.getBalance(p[1]); System.out.println(b == -1 ? "DENIED" : String.valueOf(b)); }
                case "locked" -> System.out.println(vault.isLocked() ? "yes" : "no");
            }
        }
    }
}
