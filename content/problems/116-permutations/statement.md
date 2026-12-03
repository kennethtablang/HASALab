Print every arrangement (permutation) of the letters of a word, in **alphabetical (lexicographic) order**. Use recursion: choose each unused letter for the next position, then recurse.

## Input
One word of distinct lowercase letters.

## Output
Every permutation on its own line, in alphabetical order.

## Constraints
- 1 ≤ length ≤ 7
- All letters are different

## Example
Input:
```
cab
```
Output:
```
abc
acb
bac
bca
cab
cba
```
