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
    private string $id;
    private int $quantity;
    private int $unitPrice;
    private int $discount = 0;

    public function __construct(string $id, int $quantity, int $unitPrice)
    {
        $this->id = $id;
        $this->quantity = $quantity;
        $this->unitPrice = $unitPrice;
    }

    public function amountDue(): int
    {
        return intdiv($this->quantity * $this->unitPrice * (100 - $this->discount), 100);
    }

    public function describe(): string
    {
        return "Invoice {$this->id}: {$this->amountDue()}";
    }

    public function applyDiscount(int $percent): bool
    {
        if ($percent < 1 || $percent > 50) return false;
        $this->discount = $percent;
        return true;
    }
}

class Salary implements Payable
{
    private string $employee;
    private int $monthly;

    public function __construct(string $employee, int $monthly)
    {
        $this->employee = $employee;
        $this->monthly = $monthly;
    }

    public function amountDue(): int
    {
        return $this->monthly - intdiv($this->monthly * 12, 100);
    }

    public function describe(): string
    {
        return "Salary for {$this->employee}: {$this->amountDue()}";
    }
}

class Subscription implements Payable, Discountable
{
    private string $service;
    private int $monthlyFee;
    private int $months;
    private int $discount = 0;

    public function __construct(string $service, int $monthlyFee, int $months)
    {
        $this->service = $service;
        $this->monthlyFee = $monthlyFee;
        $this->months = $months;
    }

    public function amountDue(): int
    {
        return intdiv($this->monthlyFee * $this->months * (100 - $this->discount), 100);
    }

    public function describe(): string
    {
        return "Subscription {$this->service} x{$this->months}: {$this->amountDue()}";
    }

    public function applyDiscount(int $percent): bool
    {
        if ($percent < 1 || $percent > 50) return false;
        $this->discount = $percent;
        return true;
    }
}
