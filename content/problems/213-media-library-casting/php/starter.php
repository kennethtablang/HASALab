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
        // TODO
        return "";
    }

    public static function pagesOf(MediaItem $item): int
    {
        // TODO
        return -1;
    }

    public static function totalPages(array $items): int
    {
        // TODO
        return 0;
    }

    public static function totalPlaySeconds(array $items): int
    {
        // TODO
        return 0;
    }

    public static function countByArtist(array $items, string $artist): int
    {
        // TODO
        return 0;
    }
}
