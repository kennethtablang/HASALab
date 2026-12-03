<?php
function hasa_main(): void
{
    $lines = explode("\n", stream_get_contents(STDIN));
    $n = (int)$lines[0];
    $items = [];
    for ($i = 1; $i <= $n; $i++) {
        $f = explode("|", $lines[$i]);
        $items[] = match ($f[0]) {
            "invoice" => new Invoice($f[1], (int)$f[2], (int)$f[3]),
            "salary" => new Salary($f[1], (int)$f[2]),
            default => new Subscription($f[1], (int)$f[2], (int)$f[3]),
        };
    }
    $payables = array_values(array_filter($items, fn($x) => $x instanceof Payable));
    $discountables = array_values(array_filter($items, fn($x) => $x instanceof Discountable));
    $q = (int)$lines[$n + 1];
    for ($i = 0; $i < $q; $i++) {
        $p = explode(" ", $lines[$n + 2 + $i]);
        switch ($p[0]) {
            case "discount":
                $accepted = 0;
                foreach ($discountables as $d) if ($d->applyDiscount((int)$p[1])) $accepted++;
                echo "Discount {$p[1]}% accepted by {$accepted} item(s)\n";
                break;
            case "total":
                echo "Total due: ", array_sum(array_map(fn($x) => $x->amountDue(), $payables)), "\n";
                break;
            case "list":
                foreach ($payables as $x) echo $x->describe(), "\n";
                break;
            case "largest":
                $best = $payables[0];
                foreach ($payables as $x) if ($x->amountDue() > $best->amountDue()) $best = $x;
                echo "Largest: ", $best->describe(), "\n";
                break;
        }
    }
}
hasa_main();
