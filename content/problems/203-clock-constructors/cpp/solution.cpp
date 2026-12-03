#include <cstdio>
#include <string>
using namespace std;

class Clock {
    int total;
public:
    Clock() : Clock(0, 0, 0) {}
    Clock(int hours, int minutes) : Clock(hours, minutes, 0) {}
    Clock(int hours, int minutes, int seconds) {
        total = (hours * 3600 + minutes * 60 + seconds) % 86400;
    }

    void tick(int seconds) {
        total = (total + seconds) % 86400;
    }

    string format() const {
        char buffer[16];
        snprintf(buffer, sizeof buffer, "%02d:%02d:%02d", total / 3600, total % 3600 / 60, total % 60);
        return buffer;
    }
};
