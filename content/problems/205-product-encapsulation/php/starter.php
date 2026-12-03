<?php
class Product
{
    private string $name;
    private int $price = 0;
    private int $stock = 0;

    public function __construct(string $name, int $price, int $stock)
    {
        // TODO: a blank name becomes "Unnamed"; use setPrice and setStock
        $this->name = $name;
    }

    public function getName(): string { return $this->name; }
    public function getPrice(): int { return $this->price; }
    public function getStock(): int { return $this->stock; }

    public function setPrice(int $price): void
    {
        // TODO: ignore negative values
    }

    public function setStock(int $stock): void
    {
        // TODO: ignore negative values
    }

    public function applyDiscount(int $percent): void
    {
        // TODO
    }

    public function sell(int $qty): bool
    {
        // TODO
        return false;
    }
}
