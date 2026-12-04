Write **generic** code once and use it for many types. The hidden program uses your code with `Integer`, `String` and mixed types, so it only compiles if your generics are right.

## Your task
**`class Pair<A, B>`**, an immutable pair:
- constructor `Pair(A first, B second)`, with `getFirst()` and `getSecond()`
- `Pair<B, A> swap()` returns a new pair with the values exchanged
- `toString()` returns `(<first>, <second>)`

**`class Generics`** with **static generic methods**:
- `static <T extends Comparable<T>> T maxOf(List<T> items)`: the largest item, compared with `compareTo`
- `static <T extends Comparable<T>> int countGreater(List<T> items, T threshold)`: how many items are greater than `threshold`
- `static <T> List<T> repeat(T item, int times)`: a list holding `item` `times` times

`<T extends Comparable<T>>` is a **bounded type parameter**: `T` can be any type that knows how to compare itself.

## Input (read by the hidden program)
- Line 1: integers
- Line 2: words
- Line 3: `x y`, an integer threshold and a word threshold

## Output (printed by the hidden program)
```
Max number: <maxOf(numbers)>
Max word: <maxOf(words)>
Numbers > x: <countGreater(numbers, x)>
Words > y: <countGreater(words, y)>
Pair: <new Pair<>(maxNumber, maxWord)>
Swapped: <that pair's swap()>
Repeated: <repeat(maxWord, 3)>
```

## Example
Input:
```
5 -2 17 8
pear apple zebra mango
6 m
```
Output:
```
Max number: 17
Max word: zebra
Numbers > 6: 2
Words > m: 3
Pair: (17, zebra)
Swapped: (zebra, 17)
Repeated: [zebra, zebra, zebra]
```
