<?php
function hasa_main(): void
{
    $lines = explode("\n", stream_get_contents(STDIN));
    $n = (int)$lines[0];
    $items = [];
    for ($i = 1; $i <= $n; $i++) {
        $f = explode("|", $lines[$i]);
        $items[] = match ($f[0]) {
            "book" => new Book($f[1], (int)$f[2]),
            "movie" => new Movie($f[1], (int)$f[2]),
            "song" => new Song($f[1], (int)$f[2], $f[3]),
            default => new MediaItem($f[1]),
        };
    }
    $q = (int)$lines[$n + 1];
    for ($i = 0; $i < $q; $i++) {
        $parts = explode(" ", $lines[$n + 2 + $i], 2);
        $word = $parts[0];
        $rest = $parts[1] ?? "";
        switch ($word) {
            case "describe": echo Library::describe($items[(int)$rest - 1]), "\n"; break;
            case "pages":
                $pages = Library::pagesOf($items[(int)$rest - 1]);
                echo $pages === -1 ? "not a book" : $pages, "\n";
                break;
            case "totals":
                $s = Library::totalPlaySeconds($items);
                echo "Pages: ", Library::totalPages($items), " | Play time: ", intdiv($s, 60), " min ", $s % 60, " s\n";
                break;
            case "artist": echo Library::countByArtist($items, $rest), " song(s) by {$rest}\n"; break;
        }
    }
}
hasa_main();
