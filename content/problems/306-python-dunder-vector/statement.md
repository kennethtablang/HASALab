Python's **dunder (double-underscore) methods** let your own class work with `+`, `-`, `*`, `==`, `len()`, `[]`, `bool()`, `print()` and `repr()`.

## Your task
Write `class Vector` holding integer components, created as `Vector(1, 2, 3)` (use `*components`):

| Method | Behaviour |
|---|---|
| `__repr__` | `Vector(1, 2, 3)` |
| `__str__` | `<1, 2, 3>` |
| `__len__` | the number of components |
| `__getitem__(i)` | component `i` (0-based; negative indexes work like a list's) |
| `__add__`, `__sub__` | component-wise; if the lengths differ, `raise ValueError("dimension mismatch")` |
| `__mul__(other)` | an `int` gives a scaled `Vector`; a `Vector` gives the **dot product** (an `int`; `ValueError` if the lengths differ) |
| `__rmul__` | so that `3 * v` works too |
| `__neg__` | `-v` |
| `__eq__` | same components |
| `__bool__` | `False` only when every component is 0 |

## Input (read by the hidden program)
- Line 1: `Q`
- Next `Q` lines:
  - `let NAME x1 x2 …`
  - `add A B`, `sub A B`, `dot A B`
  - `scale A k`, `rscale k A`
  - `neg A`, `eq A B`, `len A`, `bool A`
  - `item A i`, `repr A`

## Output (printed by the hidden program)
Each result printed with `print()`. A `ValueError` prints `error: <message>`.

## Example
Input:
```
6
let a 1 2 3
let b 4 5 6
add a b
dot a b
rscale 2 a
repr a
```
Output:
```
<5, 7, 9>
32
<2, 4, 6>
Vector(1, 2, 3)
```
