Print the elements of a matrix in **spiral order**: go right along the top row, down the right column, left along the bottom row, up the left column, then repeat on the inner part.

## Input
- Line 1: `R C` (rows and columns)
- Next `R` lines: `C` integers each

## Output
All `R × C` numbers in spiral order on one line, separated by spaces.

## Constraints
- 1 ≤ R, C ≤ 50
- −1000 ≤ each value ≤ 1000

## Example
Input:
```
3 4
1 2 3 4
5 6 7 8
9 10 11 12
```
Output:
```
1 2 3 4 8 12 11 10 9 5 6 7
```
