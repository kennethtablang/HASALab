<?php
$n = (int) trim(fgets(STDIN));
$nums = array_map('intval', preg_split('/\s+/', trim(fgets(STDIN))));

$largest = {{blank:1}};
for ({{blank:2}}) {
    if ($nums[$i] > $largest) {
        {{blank:3}}
    }
}
echo $largest . PHP_EOL;
