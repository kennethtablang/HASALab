Given an array, print it reversed, then print the original array rotated to the right by `K` positions.

Rotating right by 1 moves the last element to the front: `1 2 3 4` → `4 1 2 3`.

## Input
- Line 1: `N`
- Line 2: `N` integers
- Line 3: `K`

## Output
- Line 1: the array reversed
- Line 2: the original array rotated right by `K`

## Constraints
- 1 ≤ N ≤ 1000
- 0 ≤ K ≤ 10⁹ (hint: rotating by `N` gives the same array)

## Example
Input:
```
5
1 2 3 4 5
2
```
Output:
```
5 4 3 2 1
4 5 1 2 3
```
