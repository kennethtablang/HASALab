#include <stddef.h>

void swap(int *a, int *b) {
    int t = *a;
    *a = *b;
    *b = t;
}

void min_max(const int *arr, int n, int *min_out, int *max_out) {
    *min_out = *max_out = arr[0];
    for (const int *p = arr + 1; p < arr + n; p++) {
        if (*p < *min_out) *min_out = *p;
        if (*p > *max_out) *max_out = *p;
    }
}

int count_greater(const int *arr, int n, int threshold) {
    int count = 0;
    for (int i = 0; i < n; i++)
        if (*(arr + i) > threshold) count++;
    return count;
}

void reverse_in_place(int *arr, int n) {
    int *left = arr, *right = arr + n - 1;
    while (left < right) swap(left++, right--);
}

int *find_first(int *arr, int n, int target) {
    for (int *p = arr; p < arr + n; p++)
        if (*p == target) return p;
    return NULL;
}
