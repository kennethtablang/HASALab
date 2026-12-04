import java.io.*;
import java.util.*;

public class Main {
    public static void main(String[] args) throws IOException {
        BufferedReader in = new BufferedReader(new InputStreamReader(System.in));
        int k = Integer.parseInt(in.readLine().trim());

        Map<String, Integer> counts = new HashMap<>();
        int total = 0;
        String line;
        while ((line = in.readLine()) != null) {
            for (String word : line.toLowerCase().split("[^a-z]+")) {
                if (word.isEmpty()) continue;
                counts.merge(word, 1, Integer::sum);
                total++;
            }
        }

        System.out.println("Total words: " + total);
        System.out.println("Distinct words: " + counts.size());

        List<Map.Entry<String, Integer>> entries = new ArrayList<>(counts.entrySet());
        entries.sort(Map.Entry.<String, Integer>comparingByValue().reversed()
                .thenComparing(Map.Entry.comparingByKey()));
        for (int i = 0; i < Math.min(k, entries.size()); i++)
            System.out.println(entries.get(i).getKey() + " " + entries.get(i).getValue());
    }
}
