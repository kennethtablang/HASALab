Write a function `gcd(a, b)` (Euclid's algorithm) and use it to compute the least common multiple: `lcm(a, b) = a / gcd(a, b) × b`.

## Input
The first line has `T`. Each of the next `T` lines has two integers `a b`.

## Output
For each pair print `gcd lcm`.

## Constraints
- 1 ≤ T ≤ 1000
- 1 ≤ a, b ≤ 10⁹

> The LCM can reach 10¹⁸: use a 64-bit integer type (`long`, `long long`, `Int64`).

## Example
Input:
```
2
12 18
7 5
```
Output:
```
6 36
1 35
```
