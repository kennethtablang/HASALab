Move a tower of `n` disks from peg **A** to peg **C**, using peg **B** as a helper. Only one disk moves at a time, and a larger disk may never sit on a smaller one. Disks are numbered 1 (smallest) to `n` (largest).

Solve it with **recursion**: to move `n` disks from A to C, move `n−1` disks from A to B, move disk `n` from A to C, then move `n−1` disks from B to C.

## Input
One integer `n`.

## Output
One line per move: `Move disk <k> from <X> to <Y>`, then `Total moves: <count>`.

## Constraints
- 1 ≤ n ≤ 10

## Example
Input:
```
2
```
Output:
```
Move disk 1 from A to B
Move disk 2 from A to C
Move disk 1 from B to C
Total moves: 3
```
