A `Clock` can be created in three ways, so it needs **three constructors** (or, in Python, PHP and JavaScript, one constructor with **default parameter values**).

## Your task
Complete the class `Clock`:

| Created as | Time |
|---|---|
| `Clock()` | `00:00:00` |
| `Clock(hours, minutes)` | `hours:minutes:00` |
| `Clock(hours, minutes, seconds)` | `hours:minutes:seconds` |

Values that are too large roll over like a real clock: `Clock(25, 61, 70)` shows `02:02:10`. Hint: convert everything to seconds and keep `total % 86400`.

- `tick(seconds)` moves the clock forward.
- `format()` returns the time as `HH:MM:SS` with two digits each.

> **Constructor chaining:** in C#, Java and C++ write the full logic once in the 3-parameter constructor and have the others call it: `: this(h, m, 0)` in C#, `this(h, m, 0);` in Java, `: Clock(h, m, 0)` in C++.

> **Names in your language:** C# uses `Tick()` and `Format()`.

## Input (read by the hidden program)
- Line 1: `Q`
- Next `Q` lines: `clock`, `clock h m`, `clock h m s` (create a new clock) or `tick s` (advance the current clock)

## Output (printed by the hidden program)
After every command: the current clock's `format()`.

## Constraints
0 ≤ h, m, s ≤ 10 000 · 0 ≤ tick ≤ 1 000 000

## Example
Input:
```
4
clock
clock 7 30
tick 45
clock 23 59 59
```
Output:
```
00:00:00
07:30:00
07:30:45
23:59:59
```
