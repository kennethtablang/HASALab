#include <stdio.h>
#include <string.h>

static char word[8], current[8];
static int used[8], n;

static void permute(int pos) {
    if (pos == n) { current[n] = '\0'; puts(current); return; }
    for (int i = 0; i < n; i++) {
        if (used[i]) continue;
        used[i] = 1;
        current[pos] = word[i];
        permute(pos + 1);
        used[i] = 0;
    }
}

int main(void) {
    scanf("%7s", word);
    n = (int)strlen(word);
    for (int i = 0; i < n; i++)          /* sort the letters (insertion sort) */
        for (int j = i; j > 0 && word[j - 1] > word[j]; j--) {
            char t = word[j]; word[j] = word[j - 1]; word[j - 1] = t;
        }
    permute(0);
    return 0;
}
