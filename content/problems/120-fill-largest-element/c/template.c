#include <stdio.h>

int main(void) {
    int n;
    scanf("%d", &n);
    int nums[1000];
    for (int i = 0; i < n; i++) scanf("%d", &nums[i]);

    int largest = {{blank:1}};
    for ({{blank:2}}) {
        if (nums[i] > largest) {
            {{blank:3}}
        }
    }
    printf("%d\n", largest);
    return 0;
}
