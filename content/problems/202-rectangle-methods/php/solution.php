<?php
class Rectangle
{
    private int $width;
    private int $height;

    public function __construct(int $width, int $height)
    {
        $this->width = $width;
        $this->height = $height;
    }

    public function getWidth(): int { return $this->width; }
    public function getHeight(): int { return $this->height; }

    public function area(): int
    {
        return $this->width * $this->height;
    }

    public function perimeter(): int
    {
        return 2 * ($this->width + $this->height);
    }

    public function isSquare(): bool
    {
        return $this->width === $this->height;
    }

    public function scale(int $factor): void
    {
        $this->width *= $factor;
        $this->height *= $factor;
    }

    public function canFit(Rectangle $other): bool
    {
        return ($this->width <= $other->width && $this->height <= $other->height)
            || ($this->width <= $other->height && $this->height <= $other->width);
    }
}
