<?php
class Product
{
    private string $name;
    private int $price = 0;
    private int $stock = 0;

    public function __construct(string $name, int $price, int $stock)
    {
        $this->name = trim($name) === "" ? "Unnamed" : trim($name);
        $this->setPrice($price);
        $this->setStock($stock);
    }

    public function getName(): string { return $this->name; }
    public function getPrice(): int { return $this->price; }
    public function getStock(): int { return $this->stock; }

    public function setPrice(int $price): void
    {
        if ($price >= 0) $this->price = $price;
    }

    public function setStock(int $stock): void
    {
        if ($stock >= 0) $this->stock = $stock;
    }

    public function applyDiscount(int $percent): void
    {
        if ($percent >= 1 && $percent <= 90) $this->price = intdiv($this->price * (100 - $percent), 100);
    }

    public function sell(int $qty): bool
    {
        if ($qty <= 0 || $qty > $this->stock) return false;
        $this->stock -= $qty;
        return true;
    }
}
