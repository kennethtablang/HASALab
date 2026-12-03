<?php
function hasa_main(): void
{
    $lines = explode("\n", stream_get_contents(STDIN));
    $n = (int)$lines[0];
    $staff = [];
    for ($i = 1; $i <= $n; $i++) {
        $f = explode("|", $lines[$i]);
        $staff[] = match ($f[0]) {
            "salaried" => new SalariedEmployee($f[1], (int)$f[2]),
            "hourly" => new HourlyEmployee($f[1], (int)$f[2], (int)$f[3]),
            "commission" => new CommissionEmployee($f[1], (int)$f[2], (int)$f[3], (int)$f[4]),
            default => new Employee($f[1]),
        };
    }
    $best = $staff[0];
    $total = 0;
    foreach ($staff as $e) {
        echo $e->describe(), "\n";
        $total += $e->pay();
        if ($e->pay() > $best->pay()) $best = $e;
    }
    echo "Total payroll: {$total}\n";
    echo "Highest paid: ", $best->describe(), "\n";
}
hasa_main();
