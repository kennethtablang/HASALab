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
    # TODO: override channel(), format_message(text) and cost()
    pass


class SmsNotification(Notification):
    # TODO: override channel(), format_message(text) and cost()
    pass


class UrgentSms(SmsNotification):
    # TODO: override channel(), format_message(text) and cost(), reusing SmsNotification's versions
    pass
