Answer each question with **one comprehension**: a list, dict or set comprehension, or a generator expression inside a function call.

## Input
- Line 1: integers
- Line 2: words

## Output
1. The squares of the **even** numbers, in input order, separated by spaces
2. `word:length` for every **distinct** word with at least 4 letters, sorted alphabetically, separated by spaces (a **dict** comprehension, then `sorted`)
3. The distinct first letters of the words, sorted, joined with no separator (a **set** comprehension)
4. Every pair of positions `i < j` whose numbers add up to 10, as `a[i]+a[j]`, ordered by `i` then `j`, separated by spaces (a **nested** comprehension with `enumerate`)
5. `sum=<s> max=<m>`, where `s` is the sum of the odd numbers and `m` is the longest word's length (**generator expressions** inside `sum()` and `max()`; `s` is 0 when there are no odd numbers)

Print `-` for any of lines 1–4 that would be empty.

## Example
Input:
```
1 2 3 4 6 7 9 8
tree ant apple tree kiwi
```
Output:
```
4 16 36 64
apple:5 kiwi:4 tree:4
akt
1+9 2+8 3+7 4+6
sum=20 max=5
```
