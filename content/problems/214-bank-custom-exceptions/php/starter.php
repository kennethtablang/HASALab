<?php
class BankException extends Exception {}

class InsufficientFundsException extends BankException
{
    public function __construct(private string $accountId, private int $shortfall)
    {
        // TODO: call parent::__construct with a message
    }

    public function getAccountId(): string
    {
        // TODO
        return "";
    }

    public function getShortfall(): int
    {
        // TODO
        return 0;
    }
}

class AccountNotFoundException extends BankException
{
    public function __construct(private string $accountId)
    {
        // TODO
    }

    public function getAccountId(): string
    {
        // TODO
        return "";
    }
}

class InvalidAmountException extends BankException
{
    public function __construct(private int $amount)
    {
        // TODO
    }

    public function getAmount(): int
    {
        // TODO
        return 0;
    }
}

class Bank
{
    private array $accounts = [];

    private function find(string $id): int
    {
        // TODO: throw AccountNotFoundException if the account doesn't exist
        return 0;
    }

    public function open(string $id, int $initial): void
    {
        // TODO
    }

    public function deposit(string $id, int $amount): void
    {
        // TODO
    }

    public function withdraw(string $id, int $amount): void
    {
        // TODO
    }

    public function transfer(string $from, string $to, int $amount): void
    {
        // TODO
    }

    public function balance(string $id): int
    {
        // TODO
        return 0;
    }

    public function total(): int
    {
        // TODO
        return 0;
    }
}
