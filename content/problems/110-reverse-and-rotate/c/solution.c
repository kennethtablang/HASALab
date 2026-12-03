#include <stdio.h>

int main(void) {
    int n;
    long k;
    int a[1000];
    scanf("%d", &n);
    for (int i = 0; i < n; i++) scanf("%d", &a[i]);
    scanf("%ld", &k);
    for (int i = n - 1; i >= 0; i--) printf(i == n - 1 ? "%d" : " %d", a[i]);
    printf("\n");
    int shift = (int)(k % n);
    for (int i = 0; i < n; i++) printf(i == 0 ? "%d" : " %d", a[(i - shift + n) % n]);
    printf("\n");
    return 0;
}
