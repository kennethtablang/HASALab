<?php
function hasa_main(): void
{
    $lines = explode("\n", stream_get_contents(STDIN));
    $q = (int)$lines[0];
    $people = [];
    for ($i = 1; $i <= $q; $i++) {
        $parts = explode(" ", $lines[$i], 2);
        $kind = $parts[0];
        $f = explode("|", $parts[1] ?? "");
        switch ($kind) {
            case "person":
                $p = new Person($f[0], (int)$f[1]);
                $people[] = $p;
                echo $p->introduce(), "\n";
                break;
            case "student":
                $s = new Student($f[0], (int)$f[1], $f[2], (int)$f[3]);
                $people[] = $s;
                echo $s->introduce(), "\n", $s->study(), "\n";
                break;
            case "teacher":
                $t = new Teacher($f[0], (int)$f[1], $f[2]);
                $people[] = $t;
                echo $t->introduce(), "\n", $t->teach(), "\n";
                break;
            case "promote":
                $s = $people[(int)$f[0] - 1];
                echo $s->promote() ? "{$s->getName()} is now in year {$s->getYearLevel()}" : "{$s->getName()} is ready to graduate", "\n";
                break;
            case "birthday":
                $ages = [];
                foreach ($people as $p) {
                    $p->birthday();
                    $ages[] = $p->getName() . " " . $p->getAge();
                }
                echo "Ages: " . implode(", ", $ages), "\n";
                break;
        }
    }
}
hasa_main();
