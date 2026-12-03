<?php
class Ticket
{
    // TODO: a static property (shared by all tickets) that counts tickets issued

    private int $number;
    private string $holder;

    public function __construct(string $holder)
    {
        // TODO: increase the shared counter and take its value as this ticket's number
        $this->number = 0;
        $this->holder = $holder;
    }

    public function getNumber(): int { return $this->number; }
    public function getHolder(): string { return $this->holder; }

    public static function issuedCount(): int
    {
        // TODO
        return 0;
    }

    public static function resetCounter(): void
    {
        // TODO
    }
}
