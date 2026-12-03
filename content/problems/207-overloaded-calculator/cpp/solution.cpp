#include <string>
#include <vector>
using namespace std;

class Calculator {
public:
    int add(int a, int b) {
        return a + b;
    }

    int add(int a, int b, int c) {
        return a + b + c;
    }

    string add(const string& a, const string& b) {
        return a + b;
    }

    int add(const vector<int>& values) {
        int total = 0;
        for (int v : values) total += v;
        return total;
    }

    string describe(int x) {
        return "integer " + to_string(x);
    }

    string describe(const string& s) {
        return "text \"" + s + "\" (" + to_string(s.size()) + " chars)";
    }

    string describe(const vector<int>& values) {
        return "list of " + to_string(values.size()) + " numbers, total " + to_string(add(values));
    }
};
