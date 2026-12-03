Give a `Rectangle` class **methods**: some return a value computed from the object's state, one changes the state, and one takes another object as a parameter.

## Your task
Complete the class `Rectangle(width, height)`:

| Method | Does |
|---|---|
| `area()` | returns `width × height` |
| `perimeter()` | returns `2 × (width + height)` |
| `isSquare()` | returns `true` if width equals height |
| `scale(factor)` | multiplies both sides by `factor` (returns nothing) |
| `canFit(other)` | returns `true` if this rectangle fits inside rectangle `other`, possibly after turning it 90° |

The hidden program also reads the current size: `getWidth()` / `getHeight()` in Java, C++ and PHP, the `Width` / `Height` properties in C#, and the `width` / `height` attributes in Python and JavaScript.

> **Names in your language:** C# uses PascalCase (`Area()`, `IsSquare()`, `CanFit()`). Python uses snake_case (`is_square()`, `can_fit()`).

## Input (read by the hidden program)
- Line 1: `W H`
- Line 2: `Q`, the number of commands
- Next `Q` lines: `area`, `perimeter`, `square`, `scale k` or `fits W2 H2`

## Output (printed by the hidden program)
- `area` / `perimeter`: the number
- `square`: `yes` or `no`
- `scale k`: the new size as `WxH`
- `fits W2 H2`: `yes` or `no` (does the rectangle fit inside a new `Rectangle(W2, H2)`?)

## Constraints
1 ≤ W, H, W2, H2 ≤ 100 · 1 ≤ k ≤ 10 · at most two `scale` commands

## Example
Input:
```
3 5
5
area
square
fits 6 4
scale 2
perimeter
```
Output:
```
15
no
yes
6x10
32
```
