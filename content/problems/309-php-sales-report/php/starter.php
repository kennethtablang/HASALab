<?php
$lines = explode("\n", trim(stream_get_contents(STDIN)));
$n = (int)array_shift($lines);

// TODO: build $revenue[category], $itemsByCategory[category][item] and $quantity[item]
$revenue = [];
$itemsByCategory = [];
$quantity = [];

// TODO: one line per category, sorted with ksort

// TODO: the best seller: sort $quantity with uksort/uasort (quantity desc, then name)

// TODO: array_filter + array_keys + implode
echo "Over 1000: none\n";
