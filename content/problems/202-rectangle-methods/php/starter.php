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
        // TODO
        return 0;
    }

    public function perimeter(): int
    {
        // TODO
        return 0;
    }

    public function isSquare(): bool
    {
        // TODO
        return false;
    }

    public function scale(int $factor): void
    {
        // TODO: multiply both sides by $factor
    }

    public function canFit(Rectangle $other): bool
    {
        // TODO
        return false;
    }
}
