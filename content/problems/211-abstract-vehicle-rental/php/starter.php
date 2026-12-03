<?php
// TODO: make Vehicle abstract
class Vehicle
{
    private bool $available = true;

    public function __construct(private string $plate, private int $dailyRate) {}

    public function getPlate(): string { return $this->plate; }
    public function getDailyRate(): int { return $this->dailyRate; }
    public function isAvailable(): bool { return $this->available; }

    // TODO: make kind() and rentalCost($days) abstract
    public function kind(): string { return ""; }
    public function rentalCost(int $days): int { return 0; }

    public function quote(int $days): string
    {
        // TODO
        return "";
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

    // TODO: implement kind() and rentalCost($days)
}

class Motorcycle extends Vehicle
{
    // TODO: implement kind() and rentalCost($days)
}

class Truck extends Vehicle
{
    public function __construct(string $plate, int $dailyRate, private int $tons)
    {
        parent::__construct($plate, $dailyRate);
    }

    // TODO: implement kind() and rentalCost($days)
}
