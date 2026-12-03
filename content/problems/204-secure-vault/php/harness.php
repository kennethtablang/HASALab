<?php
function hasa_main(): void
{
    $lines = explode("\n", stream_get_contents(STDIN));
    [$pin, $balance] = explode(" ", $lines[0]);
    $vault = new Vault($pin, (int)$balance);
    $q = (int)$lines[1];
    for ($i = 0; $i < $q; $i++) {
        $p = explode(" ", $lines[2 + $i]);
        switch ($p[0]) {
            case "deposit": echo $vault->deposit((int)$p[1]) ? "OK" : "INVALID", "\n"; break;
            case "withdraw": echo $vault->withdraw($p[1], (int)$p[2]), "\n"; break;
            case "balance": $b = $vault->getBalance($p[1]); echo $b === -1 ? "DENIED" : $b, "\n"; break;
            case "locked": echo $vault->isLocked() ? "yes" : "no", "\n"; break;
        }
    }
}
hasa_main();
