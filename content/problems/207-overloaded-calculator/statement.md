**Method overloading** means several methods with the **same name** but **different parameter lists**. The compiler chooses one from the arguments you pass. It is also called compile-time polymorphism.

## Your task
Complete the class `Calculator` with these `add` and `describe` versions:

| Call | Returns |
|---|---|
| `add(a, b)` (two integers) | `a + b` |
| `add(a, b, c)` (three integers) | `a + b + c` |
| `add(s, t)` (two strings) | `s` and `t` joined together |
| `add(values)` (an integer array or list) | the sum of all values (`0` if empty) |
| `describe(x)` (an integer) | `integer <x>` |
| `describe(s)` (a string) | `text "<s>" (<length> chars)` |
| `describe(values)` (an integer array or list) | `list of <n> numbers, total <sum>` (reuse `add(values)`!) |

**Java, C# and C++:** write a separate method for each row (true overloading). C# uses `Add` and `Describe`.

**Python, PHP and JavaScript** have no overloading: a newer definition just replaces the old one. Write **one** `add` that takes a variable number of arguments (`*args`, `...$args`, `...args`) and **checks** what it received: `isinstance` / `is_string` / `is_array` / `typeof` / `Array.isArray`. Do the same for `describe(value)`.

## Input (read by the hidden program)
- Line 1: `Q`
- Next `Q` lines:
  - `add a b`, `add a b c` (integers)
  - `join s t` (two words)
  - `sum n x1 … xn`
  - `describe int x`
  - `describe text <rest of the line>`
  - `describe list n x1 … xn`

The hidden program converts the values to the right types and calls your method.

## Output (printed by the hidden program)
The value each call returns.

## Example
Input:
```
5
add 2 3
add 1 2 3
join HASA Lab
sum 4 10 20 30 40
describe text hello world
```
Output:
```
5
6
HASALab
100
text "hello world" (11 chars)
```
