class Notification {
    constructor(recipient, message) {
        this.recipient = recipient;
        this.message = message;
    }

    channel() { return 'NOTE'; }
    formatMessage(text) { return text; }
    cost() { return 0; }

    // Final by convention: subclasses must not override send().
    send() { return `[${this.channel()}] to ${this.recipient}: ${this.formatMessage(this.message)}`; }
}

class EmailNotification extends Notification {
    // TODO: override channel(), formatMessage(text) and cost()
}

class SmsNotification extends Notification {
    // TODO: override channel(), formatMessage(text) and cost()
}

class UrgentSms extends SmsNotification {
    // TODO: override channel(), formatMessage(text) and cost(), reusing SmsNotification's versions
}
