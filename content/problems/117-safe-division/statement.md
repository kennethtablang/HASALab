Divide pairs of numbers **without crashing**: bad input and division by zero must produce an error message instead.

A **valid integer** is an optional `-` followed by 1 to 10 digits, with a value between −10⁹ and 10⁹.

## Input
The first line has `T`. Each of the next `T` lines has exactly two tokens `a b` separated by a space.

## Output
For each line:
- `Error: invalid number` if `a` or `b` is not a valid integer
- otherwise `Error: division by zero` if `b` is 0
- otherwise `q r`: the quotient **truncated toward zero** and the remainder (which has the same sign as `a`), so that `a = q × b + r`

> **Watch out:** in Python, `-7 // 2` is `-4` (floor), but here the answer is `-3 -1`.

## Example
Input:
```
4
17 5
-7 2
3 0
ten 2
```
Output:
```
3 2
-3 -1
Error: division by zero
Error: invalid number
```
