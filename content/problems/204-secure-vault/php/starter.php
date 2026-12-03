<?php
class Vault
{
    public const MAX_ATTEMPTS = 3;

    // TODO: private properties: pin, balance, failed attempts, locked

    public function __construct(string $pin, int $balance)
    {
        // TODO
    }

    private function checkPin(string $pin): bool
    {
        // TODO
        return false;
    }

    public function deposit(int $amount): bool
    {
        // TODO
        return false;
    }

    public function withdraw(string $pin, int $amount): string
    {
        // TODO
        return "";
    }

    public function getBalance(string $pin): int
    {
        // TODO
        return -1;
    }

    public function isLocked(): bool
    {
        // TODO
        return false;
    }
}
