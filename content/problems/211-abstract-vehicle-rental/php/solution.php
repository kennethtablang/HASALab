<?php
abstract class Vehicle
{
    private bool $available = true;

    public function __construct(private string $plate, private int $dailyRate) {}

    public function getPlate(): string { return $this->plate; }
    public function getDailyRate(): int { return $this->dailyRate; }
    public function isAvailable(): bool { return $this->available; }

    abstract public function kind(): string;
    abstract public function rentalCost(int $days): int;

    public function quote(int $days): string
    {
        return "{$this->kind()} {$this->plate}: {$days} day(s) = {$this->rentalCost($days)}";
    }

    public function rent(): bool
    {
        if (!$this->available) return false;
        $this->available = false;
        return true;
    }

    public function giveBack(): bool
    {
        if ($this->available) return false;
        $this->available = true;
        return true;
    }
}

class Car extends Vehicle
{
    public function __construct(string $plate, int $dailyRate, private int $seats)
    {
        parent::__construct($plate, $dailyRate);
    }

    public function kind(): string { return "Car"; }

    public function rentalCost(int $days): int
    {
        $cost = $this->getDailyRate() * $days;
        return $days >= 7 ? intdiv($cost * 90, 100) : $cost;
    }
}

class Motorcycle extends Vehicle
{
    public function kind(): string { return "Motorcycle"; }
    public function rentalCost(int $days): int { return $this->getDailyRate() * $days + 50; }
}

class Truck extends Vehicle
{
    public function __construct(string $plate, int $dailyRate, private int $tons)
    {
        parent::__construct($plate, $dailyRate);
    }

    public function kind(): string { return "Truck"; }
    public function rentalCost(int $days): int { return $this->getDailyRate() * $days + 100 * $this->tons; }
}
