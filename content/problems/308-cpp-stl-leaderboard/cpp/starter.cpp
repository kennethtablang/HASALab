#include <algorithm>
#include <iostream>
#include <map>
#include <string>
#include <vector>
using namespace std;

int main() {
    int n;
    long long x;
    cin >> n >> x;

    // TODO: add up each player's scores in a map<string, long long>
    map<string, long long> totals;

    // TODO: copy into a vector of pairs and sort with a lambda: total desc, then name asc

    // TODO: print with shared ranks (1, 2, 2, 4)

    // TODO: count_if with a lambda
    long long atLeast = 0;
    cout << "Players with at least " << x << ": " << atLeast << "\n";
    return 0;
}
