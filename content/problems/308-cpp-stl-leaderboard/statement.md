Build a contest leaderboard with the **STL**: `std::map` for the totals, `std::vector` + `std::sort` with a **lambda comparator** for the ranking, and `std::count_if` for the statistic.

## Input
- Line 1: `N X`
- Next `N` lines: `name score`. A player can appear many times; add up their scores.

## Output
The players by total from high to low (equal totals alphabetically), as `<rank>. <name> <total>`. Equal totals share a rank, and the next rank skips accordingly (**1, 2, 2, 4**). Then:
`Players with at least X: <count>`

## Example
Input:
```
6 100
ana 50
ben 120
cara 70
ana 70
dan 40
dan 80
```
Output:
```
1. ana 120
1. ben 120
1. dan 120
4. cara 70
Players with at least 100: 3
```
