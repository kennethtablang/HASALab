#include <stdio.h>
#include <string.h>
#include <ctype.h>
#include <stdlib.h>

/* Returns 1 and stores the value if the token is a valid integer. */
static int parse(const char *s, long long *out) {
    const char *d = (*s == '-') ? s + 1 : s;
    size_t len = strlen(d);
    if (len < 1 || len > 10) return 0;
    for (size_t i = 0; i < len; i++) if (!isdigit((unsigned char)d[i])) return 0;
    long long v = strtoll(s, NULL, 10);
    if (v > 1000000000LL || v < -1000000000LL) return 0;
    *out = v;
    return 1;
}

int main(void) {
    int t;
    char x[64], y[64];
    scanf("%d", &t);
    while (t-- && scanf("%63s %63s", x, y) == 2) {
        long long a, b;
        if (!parse(x, &a) || !parse(y, &b)) puts("Error: invalid number");
        else if (b == 0) puts("Error: division by zero");
        else printf("%lld %lld\n", a / b, a % b);   /* C truncates toward zero */
    }
    return 0;
}
