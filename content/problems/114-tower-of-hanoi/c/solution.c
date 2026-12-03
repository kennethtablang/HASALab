#include <stdio.h>

static int moves = 0;

static void hanoi(int n, char source, char target, char helper) {
    if (n == 0) return;
    hanoi(n - 1, source, helper, target);
    printf("Move disk %d from %c to %c\n", n, source, target);
    moves++;
    hanoi(n - 1, helper, target, source);
}

int main(void) {
    int n;
    scanf("%d", &n);
    hanoi(n, 'A', 'C', 'B');
    printf("Total moves: %d\n", moves);
    return 0;
}
