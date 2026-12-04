<?php
class MediaItem
{
    public function __construct(private string $title) {}
    public function getTitle(): string { return $this->title; }
}

class Book extends MediaItem
{
    public function __construct(string $title, private int $pages) { parent::__construct($title); }
    public function getPages(): int { return $this->pages; }
}

class Movie extends MediaItem
{
    public function __construct(string $title, private int $minutes) { parent::__construct($title); }
    public function getMinutes(): int { return $this->minutes; }
}

class Song extends MediaItem
{
    public function __construct(string $title, private int $seconds, private string $artist) { parent::__construct($title); }
    public function getSeconds(): int { return $this->seconds; }
    public function getArtist(): string { return $this->artist; }
}

class Library
{
    public static function describe(MediaItem $item): string
    {
        if ($item instanceof Book) return "Book: {$item->getTitle()} ({$item->getPages()} pages)";
        if ($item instanceof Movie) return "Movie: {$item->getTitle()} ({$item->getMinutes()} min)";
        if ($item instanceof Song)
            return sprintf("Song: %s by %s (%d:%02d)", $item->getTitle(), $item->getArtist(), intdiv($item->getSeconds(), 60), $item->getSeconds() % 60);
        return "Item: {$item->getTitle()}";
    }

    public static function pagesOf(MediaItem $item): int
    {
        return $item instanceof Book ? $item->getPages() : -1;
    }

    public static function totalPages(array $items): int
    {
        $total = 0;
        foreach ($items as $item)
            if ($item instanceof Book) $total += $item->getPages();
        return $total;
    }

    public static function totalPlaySeconds(array $items): int
    {
        $total = 0;
        foreach ($items as $item) {
            if ($item instanceof Movie) $total += $item->getMinutes() * 60;
            elseif ($item instanceof Song) $total += $item->getSeconds();
        }
        return $total;
    }

    public static function countByArtist(array $items, string $artist): int
    {
        $count = 0;
        foreach ($items as $item)
            if ($item instanceof Song && $item->getArtist() === $artist) $count++;
        return $count;
    }
}
