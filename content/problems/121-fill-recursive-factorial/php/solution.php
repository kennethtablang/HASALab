<?php
function factorial($n) {
    if ($n <= 1) {
        return 1;
    }
    return $n * factorial($n - 1);
}

$n = (int) trim(fgets(STDIN));
echo factorial($n) . PHP_EOL;
