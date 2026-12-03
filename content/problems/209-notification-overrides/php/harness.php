<?php
function hasa_main(): void
{
    $lines = explode("\n", stream_get_contents(STDIN));
    $n = (int)$lines[0];
    $items = [];
    for ($i = 1; $i <= $n; $i++) {
        [$kind, $to, $msg] = explode("|", $lines[$i]);
        $items[] = match ($kind) {
            "email" => new EmailNotification($to, $msg),
            "sms" => new SmsNotification($to, $msg),
            "urgent" => new UrgentSms($to, $msg),
            default => new Notification($to, $msg),
        };
    }
    $total = 0;
    foreach ($items as $item) {
        echo $item->send(), " (cost ", $item->cost(), ")\n";
        $total += $item->cost();
    }
    echo "Total cost: {$total}\n";
}
hasa_main();
