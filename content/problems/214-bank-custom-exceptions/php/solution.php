<?php
class BankException extends Exception {}

class InsufficientFundsException extends BankException
{
    public function __construct(private string $accountId, private int $shortfall)
    {
        parent::__construct("Insufficient funds in {$accountId}");
    }

    public function getAccountId(): string
    {
        return $this->accountId;
    }

    public function getShortfall(): int
    {
        return $this->shortfall;
    }
}

class AccountNotFoundException extends BankException
{
    public function __construct(private string $accountId)
    {
        parent::__construct("No account {$accountId}");
    }

    public function getAccountId(): string
    {
        return $this->accountId;
    }
}

class InvalidAmountException extends BankException
{
    public function __construct(private int $amount)
    {
        parent::__construct("Invalid amount {$amount}");
    }

    public function getAmount(): int
    {
        return $this->amount;
    }
}

class Bank
{
    private array $accounts = [];

    private function find(string $id): int
    {
        if (!array_key_exists($id, $this->accounts)) throw new AccountNotFoundException($id);
        return $this->accounts[$id];
    }

    public function open(string $id, int $initial): void
    {
        if ($initial < 0) throw new InvalidAmountException($initial);
        if (array_key_exists($id, $this->accounts)) throw new BankException("Account {$id} already exists");
        $this->accounts[$id] = $initial;
    }

    public function deposit(string $id, int $amount): void
    {
        if ($amount <= 0) throw new InvalidAmountException($amount);
        $this->accounts[$id] = $this->find($id) + $amount;
    }

    public function withdraw(string $id, int $amount): void
    {
        if ($amount <= 0) throw new InvalidAmountException($amount);
        $balance = $this->find($id);
        if ($amount > $balance) throw new InsufficientFundsException($id, $amount - $balance);
        $this->accounts[$id] = $balance - $amount;
    }

    public function transfer(string $from, string $to, int $amount): void
    {
        if ($amount <= 0) throw new InvalidAmountException($amount);
        $balance = $this->find($from);
        $this->find($to);
        if ($from === $to) throw new BankException("Cannot transfer to the same account");
        if ($amount > $balance) throw new InsufficientFundsException($from, $amount - $balance);
        $this->accounts[$from] -= $amount;
        $this->accounts[$to] += $amount;
    }

    public function balance(string $id): int
    {
        return $this->find($id);
    }

    public function total(): int
    {
        return array_sum($this->accounts);
    }
}
