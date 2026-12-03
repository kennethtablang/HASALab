#include <string>
using namespace std;

class Ticket {
    // TODO: a static member (shared by all tickets) that counts tickets issued
    int number;
    string holder;
public:
    Ticket(const string& holder) {
        // TODO: increase the shared counter and take its value as this ticket's number
        number = 0;
        this->holder = holder;
    }

    int getNumber() const { return number; }
    string getHolder() const { return holder; }

    static int issuedCount() {
        // TODO
        return 0;
    }

    static void resetCounter() {
        // TODO
    }
};
