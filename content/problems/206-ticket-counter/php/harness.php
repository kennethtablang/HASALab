<?php
function hasa_main(): void
{
    $lines = explode("\n", stream_get_contents(STDIN));
    $q = (int)$lines[0];
    $tickets = [];
    for ($i = 1; $i <= $q; $i++) {
        $parts = explode(" ", $lines[$i], 2);
        $word = $parts[0];
        $rest = $parts[1] ?? "";
        switch ($word) {
            case "new":
                $t = new Ticket($rest);
                $tickets[] = $t;
                echo "Ticket #{$t->getNumber()} issued to {$rest}\n";
                break;
            case "count": echo "Issued: " . Ticket::issuedCount() . "\n"; break;
            case "reset": Ticket::resetCounter(); echo "Counter reset\n"; break;
            case "info":
                $t = $tickets[(int)$rest - 1];
                echo "Ticket #{$t->getNumber()} belongs to {$t->getHolder()}\n";
                break;
        }
    }
}
hasa_main();
