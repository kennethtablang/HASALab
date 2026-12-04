In C, a function receives **copies** of its arguments. To change the caller's variables, or to return more than one value, you pass their **addresses** and work through **pointers**.

## Your task
Implement these functions. A hidden `main` calls them.

```c
void swap(int *a, int *b);                                      /* exchange *a and *b */
void min_max(const int *arr, int n, int *min_out, int *max_out); /* store the smallest and largest */
int  count_greater(const int *arr, int n, int threshold);        /* how many elements > threshold */
void reverse_in_place(int *arr, int n);                          /* use two pointers moving inward */
int *find_first(int *arr, int n, int target);                    /* address of the first match, or NULL */
```

Try **pointer arithmetic** (`*(arr + i)`, `p++`) instead of `arr[i]` in at least one function.

## Input (read by the hidden program)
- Line 1: `N`
- Line 2: `N` integers
- Line 3: `Q`
- Next `Q` lines: `swap i j`, `minmax`, `greater t`, `reverse`, `find t` or `print`

## Output (printed by the hidden program)
- `swap` / `reverse`: nothing
- `minmax`: `min=<min> max=<max>`
- `greater t`: the count
- `find t`: the index (`pointer − arr`), or `-1` for `NULL`
- `print`: the array

## Example
Input:
```
5
4 9 -1 7 9
5
minmax
find 9
swap 0 4
reverse
print
```
Output:
```
min=-1 max=9
1
9 7 -1 9 4
```
