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

    string channel() const override { return "EMAIL"; }
    string formatMessage(const string& text) const override { return Notification::formatMessage(text) + " -- sent via HASA Mail"; }
    int cost() const override { return 1; }
};

class SmsNotification : public Notification {
public:
    using Notification::Notification;

    string channel() const override { return "SMS"; }

    string formatMessage(const string& text) const override {
        string t = Notification::formatMessage(text);
        return t.size() <= 20 ? t : t.substr(0, 17) + "...";
    }

    int cost() const override { return ((int)getMessage().size() + 19) / 20; }
};

class UrgentSms : public SmsNotification {
public:
    using SmsNotification::SmsNotification;

    string channel() const override { return "URGENT SMS"; }

    string formatMessage(const string& text) const override {
        string upper = text;
        for (char& c : upper) c = (char)toupper((unsigned char)c);
        return SmsNotification::formatMessage(upper);
    }

    int cost() const override { return SmsNotification::cost() * 2; }
};
