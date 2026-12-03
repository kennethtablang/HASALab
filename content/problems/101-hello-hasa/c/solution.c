#include <stdio.h>
#include <string.h>

int main(void) {
    char name[128];
    if (!fgets(name, sizeof name, stdin)) return 0;
    name[strcspn(name, "\r\n")] = '\0';
    printf("Hello, %s! Welcome to HASA Lab.\n", name);
    return 0;
}
