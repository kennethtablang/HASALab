<?php
class Employee
{
    public function __construct(private string $name) {}

    public function getName(): string { return $this->name; }
    public function pay(): int { return 0; }
    public function title(): string { return "Volunteer"; }
    final public function describe(): string { return "{$this->name} ({$this->title()}): {$this->pay()}"; }
}

class SalariedEmployee extends Employee
{
    public function __construct(string $name, private int $monthlySalary)
    {
        parent::__construct($name);
    }

    public function pay(): int { return $this->monthlySalary; }
    public function title(): string { return "Salaried"; }
}

class HourlyEmployee extends Employee
{
    public function __construct(string $name, private int $hourlyRate, private int $hours)
    {
        parent::__construct($name);
    }

    public function pay(): int
    {
        return $this->hourlyRate * $this->hours + intdiv(max(0, $this->hours - 160) * $this->hourlyRate, 2);
    }

    public function title(): string { return "Hourly"; }
}

class CommissionEmployee extends Employee
{
    public function __construct(string $name, private int $basePay, private int $sales, private int $percent)
    {
        parent::__construct($name);
    }

    public function pay(): int { return $this->basePay + intdiv($this->sales * $this->percent, 100); }
    public function title(): string { return "Commission"; }
}
