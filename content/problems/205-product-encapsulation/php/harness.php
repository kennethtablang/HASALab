<?php
function hasa_main(): void
{
    $lines = explode("\n", stream_get_contents(STDIN));
    [$name, $price, $stock] = explode("|", $lines[0]);
    $p = new Product($name, (int)$price, (int)$stock);
    $q = (int)$lines[1];
    for ($i = 0; $i < $q; $i++) {
        $c = explode(" ", $lines[2 + $i]);
        switch ($c[0]) {
            case "price": $p->setPrice((int)$c[1]); break;
            case "stock": $p->setStock((int)$c[1]); break;
            case "discount": $p->applyDiscount((int)$c[1]); break;
            case "sell": echo ($p->sell((int)$c[1]) ? "Sold " : "Cannot sell ") . $c[1], "\n"; break;
            case "show": echo "{$p->getName()}: price {$p->getPrice()}, stock {$p->getStock()}\n"; break;
        }
    }
}
hasa_main();
