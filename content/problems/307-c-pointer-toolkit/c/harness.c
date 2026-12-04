#include <stdio.h>
#include <string.h>

int main(void) {
    int n, q, a[1000];
    scanf("%d", &n);
    for (int i = 0; i < n; i++) scanf("%d", &a[i]);
    scanf("%d", &q);
    while (q--) {
        char cmd[16];
        scanf("%15s", cmd);
        if (strcmp(cmd, "swap") == 0) { int i, j; scanf("%d %d", &i, &j); swap(&a[i], &a[j]); }
        else if (strcmp(cmd, "minmax") == 0) { int lo, hi; min_max(a, n, &lo, &hi); printf("min=%d max=%d\n", lo, hi); }
        else if (strcmp(cmd, "greater") == 0) { int t; scanf("%d", &t); printf("%d\n", count_greater(a, n, t)); }
        else if (strcmp(cmd, "reverse") == 0) reverse_in_place(a, n);
        else if (strcmp(cmd, "find") == 0) { int t; scanf("%d", &t); int *p = find_first(a, n, t); printf("%d\n", p ? (int)(p - a) : -1); }
        else if (strcmp(cmd, "print") == 0) { for (int i = 0; i < n; i++) printf(i ? " %d" : "%d", a[i]); printf("\n"); }
    }
    return 0;
}
