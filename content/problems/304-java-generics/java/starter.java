import java.util.ArrayList;
import java.util.List;

class Pair<A, B> {
    // TODO: two private final fields, set by the constructor

    public Pair(A first, B second) {
        // TODO
    }

    public A getFirst() {
        // TODO
        return null;
    }

    public B getSecond() {
        // TODO
        return null;
    }

    public Pair<B, A> swap() {
        // TODO
        return null;
    }

    @Override
    public String toString() {
        // TODO
        return "";
    }
}

class Generics {
    public static <T extends Comparable<T>> T maxOf(List<T> items) {
        // TODO: compare with compareTo
        return null;
    }

    public static <T extends Comparable<T>> int countGreater(List<T> items, T threshold) {
        // TODO
        return 0;
    }

    public static <T> List<T> repeat(T item, int times) {
        // TODO
        return new ArrayList<>();
    }
}
