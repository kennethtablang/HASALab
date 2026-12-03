#include <cctype>
#include <string>
using namespace std;

class Notification {
    string recipient;
    string message;
public:
    Notification(const string& recipient, const string& message) : recipient(recipient), message(message) {}
    virtual ~Notification() = default;

    string getRecipient() const { return recipient; }
    string getMessage() const { return message; }

    virtual string channel() const { return "NOTE"; }
    virtual string formatMessage(const string& text) const { return text; }
    virtual int cost() const { return 0; }

    // Not virtual: subclasses cannot override send().
    string send() const { return "[" + channel() + "] to " + recipient + ": " + formatMessage(message); }
};

class EmailNotification : public Notification {
public:
    using Notification::Notification;   // inherit the constructor

    // TODO: override channel(), formatMessage(text) and cost()
};

class SmsNotification : public Notification {
public:
    using Notification::Notification;

    // TODO: override channel(), formatMessage(text) and cost()
};

class UrgentSms : public SmsNotification {
public:
    using SmsNotification::SmsNotification;

    // TODO: override channel(), formatMessage(text) and cost(), reusing SmsNotification's versions
};
