<?php
class Book
{
    // TODO: declare private properties for the title, author and year

    public function __construct(string $title, string $author, int $year)
    {
        // TODO: store the parameters in the properties
    }

    public function describe(): string
    {
        // TODO
        return "";
    }

    public function isClassic(int $currentYear): bool
    {
        // TODO
        return false;
    }
}
