#include <stdio.h>

int main(void) {
    int n;
    scanf("%d", &n);
    int width = 0;
    for (int v = n * n; v > 0; v /= 10) width++;
    for (int i = 1; i <= n; i++) {
        for (int j = 1; j <= n; j++)
            printf(j == 1 ? "%*d" : " %*d", width, i * j);
        printf("\n");
    }
    return 0;
}
