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
        $this->quantity += $n;
    }

    public function subtotal(): int
    {
        return $this->product->getPrice() * $this->quantity;
    }
}

class Cart
{
    /** @var CartItem[] */
    private array $items = [];
    private ?Coupon $coupon = null;

    public function add(Product $product, int $qty): void
    {
        foreach ($this->items as $item) {
            if ($item->getProduct()->getCode() === $product->getCode()) {
                $item->addQuantity($qty);
                return;
            }
        }
        $this->items[] = new CartItem($product, $qty);
    }

    public function remove(string $code, int $qty): int
    {
        foreach ($this->items as $index => $item) {
            if ($item->getProduct()->getCode() !== $code) continue;
            $removed = min($qty, $item->getQuantity());
            $item->addQuantity(-$removed);
            if ($item->getQuantity() === 0) array_splice($this->items, $index, 1);
            return $removed;
        }
        return 0;
    }

    public function applyCoupon(Coupon $coupon): bool
    {
        if ($this->subtotal() < $coupon->getMinTotal()) return false;
        $this->coupon = $coupon;
        return true;
    }

    public function subtotal(): int
    {
        return array_sum(array_map(fn(CartItem $i) => $i->subtotal(), $this->items));
    }

    public function discount(): int
    {
        if ($this->coupon === null || $this->subtotal() < $this->coupon->getMinTotal()) return 0;
        return intdiv($this->subtotal() * $this->coupon->getPercent(), 100);
    }

    public function total(): int
    {
        return $this->subtotal() - $this->discount();
    }

    public function itemCount(): int
    {
        return array_sum(array_map(fn(CartItem $i) => $i->getQuantity(), $this->items));
    }

    public function receipt(): string
    {
        if (!$this->items) return "Cart is empty";
        $lines = [];
        foreach ($this->items as $i)
            $lines[] = "{$i->getQuantity()} x {$i->getProduct()->getName()} @ {$i->getProduct()->getPrice()} = {$i->subtotal()}";
        $lines[] = "Subtotal: " . $this->subtotal();
        if ($this->discount() > 0) $lines[] = "Coupon {$this->coupon->getCode()}: -" . $this->discount();
        $lines[] = "Total: " . $this->total();
        return implode("\n", $lines);
    }
}
