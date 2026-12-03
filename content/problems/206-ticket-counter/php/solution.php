<?php
class Ticket
{
    private static int $count = 0;

    private int $number;
    private string $holder;

    public function __construct(string $holder)
    {
        self::$count++;
        $this->number = self::$count;
        $this->holder = $holder;
    }

    public function getNumber(): int { return $this->number; }
    public function getHolder(): string { return $this->holder; }

    public static function issuedCount(): int
    {
        return self::$count;
    }

    public static function resetCounter(): void
    {
        self::$count = 0;
    }
}
