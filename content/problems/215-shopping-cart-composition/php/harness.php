<?php
function hasa_main(): void
{
    $lines = explode("\n", stream_get_contents(STDIN));
    $pos = 0;
    $products = [];
    $coupons = [];
    $p = (int)$lines[$pos++];
    for ($i = 0; $i < $p; $i++) {
        [$code, $name, $price] = explode("|", $lines[$pos++]);
        $products[$code] = new Product($code, $name, (int)$price);
    }
    $c = (int)$lines[$pos++];
    for ($i = 0; $i < $c; $i++) {
        [$code, $percent, $min] = explode("|", $lines[$pos++]);
        $coupons[$code] = new Coupon($code, (int)$percent, (int)$min);
    }
    $cart = new Cart();
    $q = (int)$lines[$pos++];
    for ($i = 0; $i < $q; $i++) {
        $a = explode(" ", $lines[$pos++]);
        switch ($a[0]) {
            case "add": $cart->add($products[$a[1]], (int)$a[2]); echo "Added {$a[2]} x {$products[$a[1]]->getName()}\n"; break;
            case "remove":
                $removed = $cart->remove($a[1], (int)$a[2]);
                echo $removed > 0 ? "Removed {$removed} x {$products[$a[1]]->getName()}" : "{$a[1]} is not in the cart", "\n";
                break;
            case "coupon":
                $coupon = $coupons[$a[1]];
                echo $cart->applyCoupon($coupon) ? "Coupon {$coupon->getCode()} applied" : "Coupon {$coupon->getCode()} needs at least {$coupon->getMinTotal()}", "\n";
                break;
            case "count": echo "Items: ", $cart->itemCount(), "\n"; break;
            case "receipt": echo $cart->receipt(), "\n"; break;
        }
    }
}
hasa_main();
