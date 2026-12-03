#include <stdio.h>

int main(void) {
    int t;
    scanf("%d", &t);
    while (t--) {
        long s;
        scanf("%ld", &s);
        printf("%ld h %ld m %ld s\n", s / 3600, s % 3600 / 60, s % 60);
    }
    return 0;
}
