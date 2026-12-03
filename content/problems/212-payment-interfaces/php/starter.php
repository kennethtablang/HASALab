<?php
interface Payable
{
    public function amountDue(): int;
    public function describe(): string;
}

interface Discountable
{
    public function applyDiscount(int $percent): bool;
}

class Invoice implements Payable, Discountable
{
    // TODO: properties, and the constructor body

    public function __construct(string $id, int $quantity, int $unitPrice)
    {
        // TODO
    }

    public function amountDue(): int
    {
        // TODO
        return 0;
    }

    public function describe(): string
    {
        // TODO
        return "";
    }

    public function applyDiscount(int $percent): bool
    {
        // TODO
        return false;
    }
}

class Salary implements Payable
{
    // TODO: properties, and the constructor body

    public function __construct(string $employee, int $monthly)
    {
        // TODO
    }

    public function amountDue(): int
    {
        // TODO
        return 0;
    }

    public function describe(): string
    {
        // TODO
        return "";
    }
}

class Subscription implements Payable, Discountable
{
    // TODO: properties, and the constructor body

    public function __construct(string $service, int $monthlyFee, int $months)
    {
        // TODO
    }

    public function amountDue(): int
    {
        // TODO
        return 0;
    }

    public function describe(): string
    {
        // TODO
        return "";
    }

    public function applyDiscount(int $percent): bool
    {
        // TODO
        return false;
    }
}
