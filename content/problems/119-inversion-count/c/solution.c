#include <stdio.h>
#include <stdlib.h>

static long long sort_count(int *a, int *tmp, int lo, int hi) {   /* [lo, hi) */
    if (hi - lo <= 1) return 0;
    int mid = (lo + hi) / 2;
    long long count = sort_count(a, tmp, lo, mid) + sort_count(a, tmp, mid, hi);
    int i = lo, j = mid, k = lo;
    while (i < mid && j < hi) {
        if (a[i] <= a[j]) tmp[k++] = a[i++];
        else { tmp[k++] = a[j++]; count += mid - i; }
    }
    while (i < mid) tmp[k++] = a[i++];
    while (j < hi) tmp[k++] = a[j++];
    for (k = lo; k < hi; k++) a[k] = tmp[k];
    return count;
}

int main(void) {
    int n;
    scanf("%d", &n);
    int *a = malloc(sizeof(int) * n), *tmp = malloc(sizeof(int) * n);
    for (int i = 0; i < n; i++) scanf("%d", &a[i]);
    printf("%lld\n", sort_count(a, tmp, 0, n));
    free(a); free(tmp);
    return 0;
}
