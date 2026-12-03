<?php
function hasa_main(): void
{
    $lines = explode("\n", stream_get_contents(STDIN));
    $current = (int)$lines[0];
    $n = (int)$lines[1];
    for ($i = 0; $i < $n; $i++) {
        [$title, $author, $year] = explode("|", $lines[2 + $i]);
        $book = new Book($title, $author, (int)$year);
        echo $book->describe() . ($book->isClassic($current) ? " [classic]" : "") . "\n";
    }
}
hasa_main();
