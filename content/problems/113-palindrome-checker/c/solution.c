#include <stdio.h>
#include <string.h>
#include <ctype.h>

int main(void) {
    int t;
    char line[256], clean[256];
    if (scanf("%d\n", &t) != 1) return 0;
    while (t-- && fgets(line, sizeof line, stdin)) {
        int n = 0;
        for (char *p = line; *p; p++)
            if (isalnum((unsigned char)*p)) clean[n++] = (char)tolower((unsigned char)*p);
        int ok = 1;
        for (int i = 0, j = n - 1; i < j; i++, j--)
            if (clean[i] != clean[j]) { ok = 0; break; }
        puts(ok ? "YES" : "NO");
    }
    return 0;
}
