A **closure** is a function that remembers the variables of the place where it was created, even after that function has returned. Use closures to keep **private state** without classes.

## Your task
- `makeCounter(start = 0, step = 1)` returns an object with `next()` (adds `step` and returns the new value), `reset()` (goes back to `start`) and `value()`.
- `once(fn)` returns a function that calls `fn` only the **first** time it is called and returns that same result on every later call.
- `memoize(fn)` returns a function of one argument that calls `fn` only for arguments it hasn't seen before, and otherwise returns the remembered result (use a `Map`).

## Input (read by the hidden program)
- Line 1: `Q`
- Next `Q` lines:
  - `counter NAME START STEP`, `next NAME`, `reset NAME`, `value NAME`
  - `once X`: calls a shared `once`-wrapped function with `X`
  - `fib N`: the hidden program defines `fib = memoize(n => n < 2 ? n : fib(n - 1) + fib(n - 2))` once and counts how often the inner function really runs

## Output (printed by the hidden program)
- `next` / `value`: the number
- `reset`: `reset NAME`
- `once X`: `<result> (ran <k> time(s))`
- `fib N`: `fib(N) = <value>, computed <k> new value(s)`

## Constraints
N ≤ 78 (so every value fits exactly in a JavaScript number)

## Example
Input:
```
7
counter c 10 5
next c
next c
reset c
once hello
once world
fib 10
```
Output:
```
15
20
reset c
hello (ran 1 time(s))
hello (ran 1 time(s))
fib(10) = 55, computed 11 new value(s)
```
