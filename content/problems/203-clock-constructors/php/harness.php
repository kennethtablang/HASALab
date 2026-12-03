<?php
function hasa_main(): void
{
    $lines = explode("\n", stream_get_contents(STDIN));
    $q = (int)$lines[0];
    $clock = new Clock();
    for ($i = 1; $i <= $q; $i++) {
        $p = explode(" ", $lines[$i]);
        $args = array_map('intval', array_slice($p, 1));
        if ($p[0] === "tick") $clock->tick($args[0]);
        else $clock = new Clock(...$args);
        echo $clock->format(), "\n";
    }
}
hasa_main();
