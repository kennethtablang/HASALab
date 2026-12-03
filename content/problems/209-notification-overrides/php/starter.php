<?php
class Notification
{
    public function __construct(private string $recipient, private string $message) {}

    public function getRecipient(): string { return $this->recipient; }
    public function getMessage(): string { return $this->message; }

    public function channel(): string { return "NOTE"; }
    public function formatMessage(string $text): string { return $text; }
    public function cost(): int { return 0; }

    final public function send(): string
    {
        return "[{$this->channel()}] to {$this->recipient}: " . $this->formatMessage($this->message);
    }
}

class EmailNotification extends Notification
{
    // TODO: override channel(), formatMessage($text) and cost()
}

class SmsNotification extends Notification
{
    // TODO: override channel(), formatMessage($text) and cost()
}

class UrgentSms extends SmsNotification
{
    // TODO: override channel(), formatMessage($text) and cost(), reusing SmsNotification's versions
}
