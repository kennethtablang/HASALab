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

    @Override
    public String channel() { return "EMAIL"; }

    @Override
    public String formatMessage(String text) { return super.formatMessage(text) + " -- sent via HASA Mail"; }

    @Override
    public int cost() { return 1; }
}

class SmsNotification extends Notification {
    public SmsNotification(String recipient, String message) { super(recipient, message); }

    @Override
    public String channel() { return "SMS"; }

    @Override
    public String formatMessage(String text) {
        text = super.formatMessage(text);
        return text.length() <= 20 ? text : text.substring(0, 17) + "...";
    }

    @Override
    public int cost() { return (getMessage().length() + 19) / 20; }
}

class UrgentSms extends SmsNotification {
    public UrgentSms(String recipient, String message) { super(recipient, message); }

    @Override
    public String channel() { return "URGENT SMS"; }

    @Override
    public String formatMessage(String text) { return super.formatMessage(text.toUpperCase()); }

    @Override
    public int cost() { return super.cost() * 2; }
}
