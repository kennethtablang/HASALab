import java.io.*;
import java.util.*;

public class Main {
    public static void main(String[] args) throws IOException {
        BufferedReader in = new BufferedReader(new InputStreamReader(System.in));
        int k = Integer.parseInt(in.readLine().trim());

        // TODO: count every word in a HashMap<String, Integer>
        Map<String, Integer> counts = new HashMap<>();
        int total = 0;

        System.out.println("Total words: " + total);
        System.out.println("Distinct words: " + counts.size());

        // TODO: sort the entries: count descending, then word ascending; print the first K
    }
}
