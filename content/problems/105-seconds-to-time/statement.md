Convert a number of seconds into hours, minutes and seconds using integer division and the remainder (modulo) operator.

## Input
The first line has `T`. Each of the next `T` lines has a non-negative integer `s`, a number of seconds.

## Output
For each value print `H h M m S s` where `M` and `S` are less than 60.

## Constraints
- 1 ≤ T ≤ 50
- 0 ≤ s ≤ 2 000 000 000

## Example
Input:
```
2
3725
59
```
Output:
```
1 h 2 m 5 s
0 h 0 m 59 s
```
