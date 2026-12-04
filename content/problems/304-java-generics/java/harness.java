public class Main {
    public static void main(String[] args) throws java.io.IOException {
        java.io.BufferedReader in = new java.io.BufferedReader(new java.io.InputStreamReader(System.in));
        java.util.List<Integer> numbers = new java.util.ArrayList<>();
        for (String s : in.readLine().trim().split(" ")) numbers.add(Integer.parseInt(s));
        java.util.List<String> words = java.util.Arrays.asList(in.readLine().trim().split(" "));
        String[] t = in.readLine().trim().split(" ");
        Integer maxNumber = Generics.maxOf(numbers);
        String maxWord = Generics.maxOf(words);
        System.out.println("Max number: " + maxNumber);
        System.out.println("Max word: " + maxWord);
        System.out.println("Numbers > " + t[0] + ": " + Generics.countGreater(numbers, Integer.valueOf(t[0])));
        System.out.println("Words > " + t[1] + ": " + Generics.countGreater(words, t[1]));
        Pair<Integer, String> pair = new Pair<>(maxNumber, maxWord);
        Pair<String, Integer> swapped = pair.swap();
        System.out.println("Pair: " + pair);
        System.out.println("Swapped: " + swapped);
        java.util.List<String> repeated = Generics.repeat(maxWord, 3);
        System.out.println("Repeated: " + repeated);
    }
}
