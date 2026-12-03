<?php
function hasa_main(): void
{
    $lines = explode("\n", stream_get_contents(STDIN));
    echo "Vehicle is abstract: ", (new ReflectionClass('Vehicle'))->isAbstract() ? "yes" : "no", "\n";
    $n = (int)$lines[0];
    $fleet = [];
    for ($i = 1; $i <= $n; $i++) {
        $f = explode("|", $lines[$i]);
        $fleet[$f[1]] = match ($f[0]) {
            "car" => new Car($f[1], (int)$f[2], (int)$f[3]),
            "motorcycle" => new Motorcycle($f[1], (int)$f[2]),
            default => new Truck($f[1], (int)$f[2], (int)$f[3]),
        };
    }
    $q = (int)$lines[$n + 1];
    for ($i = 0; $i < $q; $i++) {
        $p = explode(" ", $lines[$n + 2 + $i]);
        switch ($p[0]) {
            case "quote": echo $fleet[$p[1]]->quote((int)$p[2]), "\n"; break;
            case "rent": echo $fleet[$p[1]]->rent() ? "Rented {$p[1]}" : "{$p[1]} is not available", "\n"; break;
            case "return": echo $fleet[$p[1]]->giveBack() ? "Returned {$p[1]}" : "{$p[1]} was not rented", "\n"; break;
            case "available":
                $free = array_keys(array_filter($fleet, fn($v) => $v->isAvailable()));
                echo "Available: ", $free ? implode(", ", $free) : "none", "\n";
                break;
            case "cheapest":
                $days = (int)$p[1];
                $best = null;
                foreach ($fleet as $v)
                    if ($v->isAvailable() && ($best === null || $v->rentalCost($days) < $best->rentalCost($days))) $best = $v;
                echo "Cheapest: ", $best ? $best->quote($days) : "none", "\n";
                break;
        }
    }
}
hasa_main();
