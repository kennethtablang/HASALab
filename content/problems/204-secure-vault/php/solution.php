<?php
class Vault
{
    public const MAX_ATTEMPTS = 3;

    private string $pin;
    private int $balance;
    private int $failed = 0;
    private bool $locked = false;

    public function __construct(string $pin, int $balance)
    {
        $this->pin = $pin;
        $this->balance = $balance;
    }

    private function checkPin(string $pin): bool
    {
        if ($this->locked) return false;
        if ($pin === $this->pin) {
            $this->failed = 0;
            return true;
        }
        $this->failed++;
        if ($this->failed >= self::MAX_ATTEMPTS) $this->locked = true;
        return false;
    }

    public function deposit(int $amount): bool
    {
        if ($amount <= 0) return false;
        $this->balance += $amount;
        return true;
    }

    public function withdraw(string $pin, int $amount): string
    {
        if ($this->locked) return "LOCKED";
        if (!$this->checkPin($pin)) return "WRONG PIN";
        if ($amount <= 0) return "INVALID";
        if ($amount > $this->balance) return "INSUFFICIENT";
        $this->balance -= $amount;
        return "OK";
    }

    public function getBalance(string $pin): int
    {
        return $this->checkPin($pin) ? $this->balance : -1;
    }

    public function isLocked(): bool
    {
        return $this->locked;
    }
}
