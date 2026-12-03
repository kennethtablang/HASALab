<?php
class Book
{
    private string $title;
    private string $author;
    private int $year;

    public function __construct(string $title, string $author, int $year)
    {
        $this->title = $title;
        $this->author = $author;
        $this->year = $year;
    }

    public function describe(): string
    {
        return "{$this->title} by {$this->author} ({$this->year})";
    }

    public function isClassic(int $currentYear): bool
    {
        return $currentYear - $this->year >= 50;
    }
}
