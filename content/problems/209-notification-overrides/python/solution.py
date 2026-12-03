class Notification:
    def __init__(self, recipient, message):
        self.recipient = recipient
        self.message = message

    def channel(self):
        return "NOTE"

    def format_message(self, text):
        return text

    def cost(self):
        return 0

    def send(self):
        """Final by convention: subclasses must not override send()."""
        return f"[{self.channel()}] to {self.recipient}: {self.format_message(self.message)}"


class EmailNotification(Notification):
    def channel(self):
        return "EMAIL"

    def format_message(self, text):
        return super().format_message(text) + " -- sent via HASA Mail"

    def cost(self):
        return 1


class SmsNotification(Notification):
    def channel(self):
        return "SMS"

    def format_message(self, text):
        text = super().format_message(text)
        return text if len(text) <= 20 else text[:17] + "..."

    def cost(self):
        return (len(self.message) + 19) // 20


class UrgentSms(SmsNotification):
    def channel(self):
        return "URGENT SMS"

    def format_message(self, text):
        return super().format_message(text.upper())

    def cost(self):
        return super().cost() * 2
