#include <stdio.h>

static int is_prime(int x) {
    if (x < 2) return 0;
    if (x % 2 == 0) return x == 2;
    for (int d = 3; d * d <= x; d += 2)
        if (x % d == 0) return 0;
    return 1;
}

int main(void) {
    int a, b, count = 0;
    scanf("%d %d", &a, &b);
    for (int x = a; x <= b; x++) count += is_prime(x);
    printf("%d\n", count);
    int first = 1;
    for (int x = a; x <= b; x++)
        if (is_prime(x)) { printf(first ? "%d" : " %d", x); first = 0; }
    printf("\n");
    return 0;
}
