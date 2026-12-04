#include <iostream>
#include <vector>
using namespace std;

int main() {
    int n;
    cin >> n;
    vector<int> nums(n);
    for (int i = 0; i < n; i++) cin >> nums[i];

    int largest = {{blank:1}};
    for ({{blank:2}}) {
        if (nums[i] > largest) {
            {{blank:3}}
        }
    }
    cout << largest << endl;
    return 0;
}
