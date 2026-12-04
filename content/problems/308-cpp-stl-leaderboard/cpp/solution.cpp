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

    map<string, long long> totals;
    for (int i = 0; i < n; i++) {
        string name;
        long long score;
        cin >> name >> score;
        totals[name] += score;
    }

    vector<pair<string, long long>> board(totals.begin(), totals.end());
    sort(board.begin(), board.end(), [](const auto& a, const auto& b) {
        if (a.second != b.second) return a.second > b.second;
        return a.first < b.first;
    });

    for (size_t i = 0; i < board.size(); i++) {
        size_t rank = i + 1;
        if (i > 0 && board[i].second == board[i - 1].second) {
            size_t j = i;
            while (j > 0 && board[j - 1].second == board[i].second) j--;
            rank = j + 1;
        }
        cout << rank << ". " << board[i].first << " " << board[i].second << "\n";
    }

    long long atLeast = count_if(board.begin(), board.end(), [x](const auto& p) { return p.second >= x; });
    cout << "Players with at least " << x << ": " << atLeast << "\n";
    return 0;
}
