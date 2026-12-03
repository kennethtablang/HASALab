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
    #[\Override]
    public function channel(): string { return "EMAIL"; }

    #[\Override]
    public function formatMessage(string $text): string { return parent::formatMessage($text) . " -- sent via HASA Mail"; }

    #[\Override]
    public function cost(): int { return 1; }
}

class SmsNotification extends Notification
{
    #[\Override]
    public function channel(): string { return "SMS"; }

    #[\Override]
    public function formatMessage(string $text): string
    {
        $text = parent::formatMessage($text);
        return strlen($text) <= 20 ? $text : substr($text, 0, 17) . "...";
    }

    #[\Override]
    public function cost(): int { return intdiv(strlen($this->getMessage()) + 19, 20); }
}

class UrgentSms extends SmsNotification
{
    #[\Override]
    public function channel(): string { return "URGENT SMS"; }

    #[\Override]
    public function formatMessage(string $text): string { return parent::formatMessage(strtoupper($text)); }

    #[\Override]
    public function cost(): int { return parent::cost() * 2; }
}
