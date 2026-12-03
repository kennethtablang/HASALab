#include <stdio.h>

int main(void) {
    long a, b, c;
    scanf("%ld %ld %ld", &a, &b, &c);
    long largest = a;
    if (b > largest) largest = b;
    if (c > largest) largest = c;
    printf("%ld\n", largest);
    return 0;
}
