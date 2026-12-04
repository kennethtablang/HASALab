<?php
$n = (int) trim(fgets(STDIN));
$nums = array_map('intval', preg_split('/\s+/', trim(fgets(STDIN))));

$largest = $nums[0];
for ($i = 1; $i < $n; $i++) {
    if ($nums[$i] > $largest) {
        $largest = $nums[$i];
    }
}
echo $largest . PHP_EOL;
