public class Main {
    public static void main(String[] args) throws java.io.IOException {
        java.io.BufferedReader in = new java.io.BufferedReader(new java.io.InputStreamReader(System.in));
        int n = Integer.parseInt(in.readLine().trim());
        java.util.List<MediaItem> items = new java.util.ArrayList<>();
        for (int i = 0; i < n; i++) {
            String[] f = in.readLine().split("\\|");
            items.add(switch (f[0]) {
                case "book" -> new Book(f[1], Integer.parseInt(f[2]));
                case "movie" -> new Movie(f[1], Integer.parseInt(f[2]));
                case "song" -> new Song(f[1], Integer.parseInt(f[2]), f[3]);
                default -> new MediaItem(f[1]);
            });
        }
        int q = Integer.parseInt(in.readLine().trim());
        for (int i = 0; i < q; i++) {
            String line = in.readLine();
            int sp = line.indexOf(' ');
            String word = sp < 0 ? line : line.substring(0, sp);
            String rest = sp < 0 ? "" : line.substring(sp + 1);
            switch (word) {
                case "describe" -> System.out.println(Library.describe(items.get(Integer.parseInt(rest) - 1)));
                case "pages" -> {
                    int pages = Library.pagesOf(items.get(Integer.parseInt(rest) - 1));
                    System.out.println(pages == -1 ? "not a book" : String.valueOf(pages));
                }
                case "totals" -> {
                    int s = Library.totalPlaySeconds(items);
                    System.out.println("Pages: " + Library.totalPages(items) + " | Play time: " + s / 60 + " min " + s % 60 + " s");
                }
                case "artist" -> System.out.println(Library.countByArtist(items, rest) + " song(s) by " + rest);
            }
        }
    }
}
