<?php
function hasa_main(): void
{
    $lines = explode("\n", stream_get_contents(STDIN));
    $calc = new Calculator();
    $q = (int)$lines[0];
    for ($i = 1; $i <= $q; $i++) {
        $line = $lines[$i];
        $p = explode(" ", $line);
        if ($p[0] === "add") echo $calc->add(...array_map('intval', array_slice($p, 1))), "\n";
        elseif ($p[0] === "join") echo $calc->add($p[1], $p[2]), "\n";
        elseif ($p[0] === "sum") echo $calc->add(array_map('intval', array_slice($p, 2, (int)$p[1]))), "\n";
        elseif ($p[1] === "int") echo $calc->describe((int)$p[2]), "\n";
        elseif ($p[1] === "text") echo $calc->describe(substr($line, strlen("describe text "))), "\n";
        else echo $calc->describe(array_map('intval', array_slice($p, 3, (int)$p[2]))), "\n";
    }
}
hasa_main();
