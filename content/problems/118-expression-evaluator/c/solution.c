#include <stdio.h>
#include <string.h>
#include <ctype.h>

static char s[256];
static int pos, failed;

static long long expression(void);

static char peek(void) { while (s[pos] == ' ') pos++; return s[pos]; }

static long long factor(void) {
    if (peek() == '(') { pos++; long long v = expression(); peek(); pos++; return v; }
    long long v = 0;
    while (isdigit((unsigned char)s[pos])) v = v * 10 + (s[pos++] - '0');
    return v;
}

static long long term(void) {
    long long v = factor();
    for (char op = peek(); op == '*' || op == '/'; op = peek()) {
        pos++;
        long long r = factor();
        if (op == '*') v *= r;
        else if (r == 0) failed = 1;
        else v /= r;
    }
    return v;
}

static long long expression(void) {
    long long v = term();
    for (char op = peek(); op == '+' || op == '-'; op = peek()) {
        pos++;
        long long r = term();
        v = op == '+' ? v + r : v - r;
    }
    return v;
}

int main(void) {
    int t;
    if (scanf("%d\n", &t) != 1) return 0;
    while (t-- && fgets(s, sizeof s, stdin)) {
        s[strcspn(s, "\r\n")] = '\0';
        pos = 0; failed = 0;
        long long v = expression();
        if (failed) puts("Error"); else printf("%lld\n", v);
    }
    return 0;
}
