<?php
$lines = explode("\n", trim(stream_get_contents(STDIN)));
$n = (int)array_shift($lines);

$revenue = [];
$itemsByCategory = [];
$quantity = [];
foreach (array_slice($lines, 0, $n) as $line) {
    [$category, $item, $qty, $price] = explode("|", $line);
    $revenue[$category] = ($revenue[$category] ?? 0) + (int)$qty * (int)$price;
    $itemsByCategory[$category][$item] = true;
    $quantity[$item] = ($quantity[$item] ?? 0) + (int)$qty;
}

ksort($revenue, SORT_STRING);
foreach ($revenue as $category => $amount) {
    $count = count($itemsByCategory[$category]);
    echo "{$category}: {$amount} ({$count} item(s))\n";
}

$names = array_keys($quantity);
usort($names, fn($a, $b) => $quantity[$b] <=> $quantity[$a] ?: strcmp($a, $b));
echo "Best seller: {$names[0]} ({$quantity[$names[0]]})\n";

$big = array_keys(array_filter($revenue, fn($amount) => $amount > 1000));
echo "Over 1000: " . ($big ? implode(", ", $big) : "none") . "\n";
