#include <stdio.h>

int main(void) {
    int r, c, m[50][50], first = 1;
    scanf("%d %d", &r, &c);
    for (int i = 0; i < r; i++)
        for (int j = 0; j < c; j++) scanf("%d", &m[i][j]);
    int top = 0, bottom = r - 1, left = 0, right = c - 1;
    #define OUT(v) do { printf(first ? "%d" : " %d", (v)); first = 0; } while (0)
    while (top <= bottom && left <= right) {
        for (int j = left; j <= right; j++) OUT(m[top][j]);
        for (int i = top + 1; i <= bottom; i++) OUT(m[i][right]);
        if (top < bottom) for (int j = right - 1; j >= left; j--) OUT(m[bottom][j]);
        if (left < right) for (int i = bottom - 1; i > top; i--) OUT(m[i][left]);
        top++; bottom--; left++; right--;
    }
    printf("\n");
    return 0;
}
