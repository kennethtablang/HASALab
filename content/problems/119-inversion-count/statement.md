An **inversion** is a pair of positions `i < j` with `a[i] > a[j]`. Count the inversions in an array.

The array can have 200 000 elements, so checking every pair (about 2 × 10¹⁰ comparisons) is far too slow. You need an `O(n log n)` algorithm, for example a **modified merge sort** that counts, while merging, how many elements of the left half are greater than each element taken from the right half.

## Input
- Line 1: `n`
- Line 2: `n` integers

## Output
The number of inversions.

## Constraints
- 1 ≤ n ≤ 200 000
- −10⁹ ≤ a[i] ≤ 10⁹
- The answer can exceed 2³¹: use a 64-bit integer

## Example
Input:
```
5
2 4 1 3 5
```
Output:
```
3
```
The inversions are (2, 1), (4, 1) and (4, 3).
