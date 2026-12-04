Build a class report with **LINQ**: one query per question, no hand-written loops for grouping or sorting.

## Input
- Line 1: `N`
- Next `N` lines: `name|section|grade` (grade is an integer 0–100)

## Output
1. For each section, in alphabetical order:
   `Section <s>: <count> student(s), top <name> (<grade>), passed <k>`
   The top student has the highest grade; on a tie, the alphabetically first name. A grade of 75 or more passes.
2. `Honor roll: ` followed by the names with grade ≥ 90, highest grade first (ties alphabetically), comma-separated; or `none`.

Compare names and sections with ordinal (plain character) ordering: `StringComparer.Ordinal`.

## Useful LINQ
`GroupBy`, `OrderBy` / `OrderByDescending`, `ThenBy`, `Where`, `Select`, `Count`, `First`, `string.Join`.

## Example
Input:
```
5
Ana|BSIT-1A|95
Ben|BSIT-1B|74
Cara|BSIT-1A|88
Dan|BSIT-1B|90
Eve|BSIT-1A|95
```
Output:
```
Section BSIT-1A: 3 student(s), top Ana (95), passed 3
Section BSIT-1B: 2 student(s), top Dan (90), passed 1
Honor roll: Ana, Eve, Dan
```
