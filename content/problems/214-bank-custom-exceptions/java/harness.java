public class Main {
    public static void main(String[] args) throws java.io.IOException {
        java.io.BufferedReader in = new java.io.BufferedReader(new java.io.InputStreamReader(System.in));
        Bank bank = new Bank();
        int q = Integer.parseInt(in.readLine().trim());
        for (int i = 0; i < q; i++) {
            String[] p = in.readLine().split(" ");
            try {
                switch (p[0]) {
                    case "open" -> { bank.open(p[1], Integer.parseInt(p[2])); System.out.println("Opened " + p[1] + " with " + p[2]); }
                    case "deposit" -> { bank.deposit(p[1], Integer.parseInt(p[2])); System.out.println(p[1] + ": " + bank.balance(p[1])); }
                    case "withdraw" -> { bank.withdraw(p[1], Integer.parseInt(p[2])); System.out.println(p[1] + ": " + bank.balance(p[1])); }
                    case "transfer" -> {
                        bank.transfer(p[1], p[2], Integer.parseInt(p[3]));
                        System.out.println(p[1] + ": " + bank.balance(p[1]) + ", " + p[2] + ": " + bank.balance(p[2]));
                    }
                    case "balance" -> System.out.println(p[1] + ": " + bank.balance(p[1]));
                }
            } catch (InsufficientFundsException e) {
                System.out.println("Error: insufficient funds in " + e.getAccountId() + " (short by " + e.getShortfall() + ")");
            } catch (AccountNotFoundException e) {
                System.out.println("Error: no account " + e.getAccountId());
            } catch (InvalidAmountException e) {
                System.out.println("Error: invalid amount " + e.getAmount());
            } catch (BankException e) {
                System.out.println("Error: " + e.getMessage());
            }
        }
        System.out.println("Total in bank: " + bank.total());
    }
}
