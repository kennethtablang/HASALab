public class Notification {
    private final String recipient;
    private final String message;

    public Notification(String recipient, String message) {
        this.recipient = recipient;
        this.message = message;
    }

    public String getRecipient() { return recipient; }
    public String getMessage() { return message; }

    public String channel() { return "NOTE"; }
    public String formatMessage(String text) { return text; }
    public int cost() { return 0; }

    public final String send() {
        return "[" + channel() + "] to " + recipient + ": " + formatMessage(message);
    }
}

class EmailNotification extends Notification {
    public EmailNotification(String recipient, String message) { super(recipient, message); }

    // TODO: override channel(), formatMessage(text) and cost()
}

class SmsNotification extends Notification {
    public SmsNotification(String recipient, String message) { super(recipient, message); }

    // TODO: override channel(), formatMessage(text) and cost()
}

class UrgentSms extends SmsNotification {
    public UrgentSms(String recipient, String message) { super(recipient, message); }

    // TODO: override channel(), formatMessage(text) and cost(), reusing SmsNotification's versions
}
