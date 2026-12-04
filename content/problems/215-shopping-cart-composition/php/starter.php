<?php
class Product
{
    public function __construct(private string $code, private string $name, private int $price) {}
    public function getCode(): string { return $this->code; }
    public function getName(): string { return $this->name; }
    public function getPrice(): int { return $this->price; }
}

class Coupon
{
    public function __construct(private string $code, private int $percent, private int $minTotal) {}
    public function getCode(): string { return $this->code; }
    public function getPercent(): int { return $this->percent; }
    public function getMinTotal(): int { return $this->minTotal; }
}

class CartItem
{
    public function __construct(private Product $product, private int $quantity) {}

    public function getProduct(): Product { return $this->product; }
    public function getQuantity(): int { return $this->quantity; }

    public function addQuantity(int $n): void
    {
        // TODO
    }

    public function subtotal(): int
    {
        // TODO
        return 0;
    }
}

class Cart
{
    // TODO: the cart owns an array of CartItems, and may have a coupon

    public function add(Product $product, int $qty): void
    {
        // TODO
    }

    public function remove(string $code, int $qty): int
    {
        // TODO
        return 0;
    }

    public function applyCoupon(Coupon $coupon): bool
    {
        // TODO
        return false;
    }

    public function subtotal(): int
    {
        // TODO
        return 0;
    }

    public function discount(): int
    {
        // TODO
        return 0;
    }

    public function total(): int
    {
        // TODO
        return 0;
    }

    public function itemCount(): int
    {
        // TODO
        return 0;
    }

    public function receipt(): string
    {
        // TODO
        return "";
    }
}
