<?php
function hasa_main(): void
{
    $lines = explode("\n", stream_get_contents(STDIN));
    $bank = new Bank();
    $q = (int)$lines[0];
    for ($i = 1; $i <= $q; $i++) {
        $p = explode(" ", $lines[$i]);
        try {
            switch ($p[0]) {
                case "open": $bank->open($p[1], (int)$p[2]); echo "Opened {$p[1]} with {$p[2]}\n"; break;
                case "deposit": $bank->deposit($p[1], (int)$p[2]); echo "{$p[1]}: ", $bank->balance($p[1]), "\n"; break;
                case "withdraw": $bank->withdraw($p[1], (int)$p[2]); echo "{$p[1]}: ", $bank->balance($p[1]), "\n"; break;
                case "transfer":
                    $bank->transfer($p[1], $p[2], (int)$p[3]);
                    echo "{$p[1]}: ", $bank->balance($p[1]), ", {$p[2]}: ", $bank->balance($p[2]), "\n";
                    break;
                case "balance": $balance = $bank->balance($p[1]); echo "{$p[1]}: {$balance}\n"; break;
            }
        } catch (InsufficientFundsException $e) {
            echo "Error: insufficient funds in {$e->getAccountId()} (short by {$e->getShortfall()})\n";
        } catch (AccountNotFoundException $e) {
            echo "Error: no account {$e->getAccountId()}\n";
        } catch (InvalidAmountException $e) {
            echo "Error: invalid amount {$e->getAmount()}\n";
        } catch (BankException $e) {
            echo "Error: {$e->getMessage()}\n";
        }
    }
    echo "Total in bank: ", $bank->total(), "\n";
}
hasa_main();
