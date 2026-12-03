Create a **class** `Book` and let the hidden program create `Book` **objects** from the input.

## Your task
Complete the class `Book`:

- A constructor that takes `title`, `author` and `year` and stores them in the object.
- `describe()` returns `"<title> by <author> (<year>)"`.
- `isClassic(currentYear)` returns `true` when the book is at least 50 years old (`currentYear − year ≥ 50`).

You only write the class. A hidden `main` program reads the input, creates one `Book` per line and prints the results.

> **Names in your language:** C# uses `Describe()` and `IsClassic()`. Python uses `describe()` and `is_classic()`.

## Input (read by the hidden program)
- Line 1: the current year
- Line 2: `N`, the number of books
- Next `N` lines: `title|author|year`

## Output (printed by the hidden program)
For each book: `describe()`, followed by ` [classic]` if `isClassic(currentYear)` is true.

## Example
Input:
```
2026
2
Noli Me Tangere|Jose Rizal|1887
Clean Code|Robert C. Martin|2008
```
Output:
```
Noli Me Tangere by Jose Rizal (1887) [classic]
Clean Code by Robert C. Martin (2008)
```
