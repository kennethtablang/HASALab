#include <stdio.h>
#include <string.h>
#include <ctype.h>

int main(void) {
    char line[1100];
    if (!fgets(line, sizeof line, stdin)) return 0;
    line[strcspn(line, "\r\n")] = '\0';
    int v = 0, c = 0, o = 0;
    for (char *p = line; *p; p++) {
        if (strchr("aeiouAEIOU", *p)) v++;
        else if (isalpha((unsigned char)*p)) c++;
        else o++;
    }
    printf("Vowels: %d\nConsonants: %d\nOthers: %d\n", v, c, o);
    return 0;
}
