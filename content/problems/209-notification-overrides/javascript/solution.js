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
    channel() { return 'EMAIL'; }
    formatMessage(text) { return super.formatMessage(text) + ' -- sent via HASA Mail'; }
    cost() { return 1; }
}

class SmsNotification extends Notification {
    channel() { return 'SMS'; }

    formatMessage(text) {
        text = super.formatMessage(text);
        return text.length <= 20 ? text : text.slice(0, 17) + '...';
    }

    cost() { return Math.floor((this.message.length + 19) / 20); }
}

class UrgentSms extends SmsNotification {
    channel() { return 'URGENT SMS'; }
    formatMessage(text) { return super.formatMessage(text.toUpperCase()); }
    cost() { return super.cost() * 2; }
}
