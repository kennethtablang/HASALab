<?php
function hasa_main(): void
{
    $lines = explode("\n", stream_get_contents(STDIN));
    [$w, $h] = array_map('intval', explode(" ", $lines[0]));
    $r = new Rectangle($w, $h);
    $q = (int)$lines[1];
    for ($i = 0; $i < $q; $i++) {
        $p = explode(" ", $lines[2 + $i]);
        switch ($p[0]) {
            case "area": echo $r->area(), "\n"; break;
            case "perimeter": echo $r->perimeter(), "\n"; break;
            case "square": echo $r->isSquare() ? "yes" : "no", "\n"; break;
            case "scale": $r->scale((int)$p[1]); echo $r->getWidth(), "x", $r->getHeight(), "\n"; break;
            case "fits": echo $r->canFit(new Rectangle((int)$p[1], (int)$p[2])) ? "yes" : "no", "\n"; break;
        }
    }
}
hasa_main();
