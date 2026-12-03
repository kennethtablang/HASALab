<?php
class Clock
{
    private int $total;

    public function __construct(int $hours = 0, int $minutes = 0, int $seconds = 0)
    {
        $this->total = ($hours * 3600 + $minutes * 60 + $seconds) % 86400;
    }

    public function tick(int $seconds): void
    {
        $this->total = ($this->total + $seconds) % 86400;
    }

    public function format(): string
    {
        return sprintf("%02d:%02d:%02d", intdiv($this->total, 3600), intdiv($this->total % 3600, 60), $this->total % 60);
    }
}
