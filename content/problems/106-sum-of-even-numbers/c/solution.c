#include <stdio.h>

int main(void) {
    int n;
    scanf("%d", &n);
    long total = 0;
    for (int i = 0; i < n; i++) {
        long x;
        scanf("%ld", &x);
        if (x % 2 == 0) total += x;
    }
    printf("%ld\n", total);
    return 0;
}
