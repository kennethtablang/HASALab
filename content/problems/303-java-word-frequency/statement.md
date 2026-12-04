Count words with the **Java Collections Framework**: a `HashMap<String, Integer>` for the counts, then a `List` of entries sorted with a `Comparator`.

## Input
- Line 1: `K`
- Then any number of lines of text, until the end of input

A **word** is a run of English letters `A–Z`/`a–z`; everything else separates words. Count words case-insensitively (convert them to lower case).

## Output
```
Total words: <T>
Distinct words: <D>
```
then the `K` most frequent words as `<word> <count>`, by count from high to low; equal counts in alphabetical order. If there are fewer than `K` distinct words, print them all.

## Example
Input:
```
3
The cat and the hat.
THE END, and that's that!
```
Output:
```
Total words: 11
Distinct words: 7
the 3
and 2
that 2
```
