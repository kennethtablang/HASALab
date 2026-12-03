#include <string>
using namespace std;

class Ticket {
    inline static int count = 0;
    int number;
    string holder;
public:
    Ticket(const string& holder) {
        count++;
        number = count;
        this->holder = holder;
    }

    int getNumber() const { return number; }
    string getHolder() const { return holder; }

    static int issuedCount() {
        return count;
    }

    static void resetCounter() {
        count = 0;
    }
};
