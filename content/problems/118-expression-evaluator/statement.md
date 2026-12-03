Evaluate arithmetic expressions with `+ - * /`, parentheses and non-negative integers. Usual precedence applies: `*` and `/` before `+` and `-`, left to right; parentheses first.

Integer division **truncates toward zero**. If any division by zero occurs, print `Error` for that expression.

> Suggested approach: a recursive-descent parser with three functions: `expression` (handles `+ -`), `term` (handles `* /`) and `factor` (a number or a parenthesized expression).

## Input
The first line has `T`. Each of the next `T` lines is an expression. Spaces may appear anywhere between tokens.

## Output
The value of each expression, or `Error`.

## Constraints
- 1 ≤ T ≤ 100, each expression ≤ 200 characters and valid
- Numbers ≤ 10⁹; every intermediate result fits in a signed 64-bit integer
- There is no unary minus

## Example
Input:
```
3
2 + 3 * 4
(2 + 3) * 4
7 - 10 / (5 - 5)
```
Output:
```
14
20
Error
```
