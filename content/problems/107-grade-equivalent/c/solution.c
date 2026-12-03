#include <stdio.h>

static const char *grade(int s) {
    if (s < 0 || s > 100) return "Invalid";
    if (s >= 97) return "1.00";
    if (s >= 94) return "1.25";
    if (s >= 91) return "1.50";
    if (s >= 88) return "1.75";
    if (s >= 85) return "2.00";
    if (s >= 82) return "2.25";
    if (s >= 79) return "2.50";
    if (s >= 76) return "2.75";
    if (s == 75) return "3.00";
    return "5.00";
}

int main(void) {
    int t, s;
    scanf("%d", &t);
    while (t-- && scanf("%d", &s) == 1) puts(grade(s));
    return 0;
}
