#include <cstdio>
#include <string>
using namespace std;

class Clock {
    // TODO: a field that holds the time as seconds since midnight
public:
    // TODO: delegate to the 3-parameter constructor
    Clock() {}
    // TODO: delegate to the 3-parameter constructor
    Clock(int hours, int minutes) {}
    Clock(int hours, int minutes, int seconds) {
        // TODO
    }

    void tick(int seconds) {
        // TODO
    }

    string format() const {
        // TODO
        return "00:00:00";
    }
};
