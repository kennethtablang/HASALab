Use **access modifiers** to protect a vault. Its PIN, balance and failed-attempt counter must be **private**: the only way to reach the money is through the public methods, and those check the PIN.

## Your task
Complete the class `Vault(pin, balance)`:

**Private** (not reachable from outside the class):
- the PIN, the balance, the number of consecutive failed PIN attempts and whether the vault is locked
- a helper `checkPin(pin)`:
  - if the vault is locked, it returns `false`
  - if the PIN is correct, it resets the failed attempts to 0 and returns `true`
  - otherwise it counts one more failed attempt (**3 in a row lock the vault for good**) and returns `false`

**Public:**

| Method | Returns |
|---|---|
| `deposit(amount)` | `true` and adds the amount if `amount > 0`, else `false` (no PIN needed; works even when locked) |
| `withdraw(pin, amount)` | `"LOCKED"` if locked, else `"WRONG PIN"` if `checkPin` fails, else `"INVALID"` if `amount ≤ 0`, else `"INSUFFICIENT"` if `amount > balance`, else `"OK"` after taking the money |
| `getBalance(pin)` | the balance if `checkPin` succeeds, else `-1` |
| `isLocked()` | whether the vault is locked |

> **Private in your language:** `private` in C#, Java, C++ and PHP; `#field` and `#method()` in JavaScript; a double underscore (`self.__pin`, `def __check_pin`) in Python.
>
> **Names in your language:** C# uses `Deposit`, `Withdraw`, `GetBalance`, `IsLocked`. Python uses `deposit`, `withdraw`, `get_balance`, `is_locked`.

## Input (read by the hidden program)
- Line 1: `PIN BALANCE`. The PIN is a string of digits; keep it as text, because `0042` is not `42`.
- Line 2: `Q`
- Next `Q` lines: `deposit A`, `withdraw PIN A`, `balance PIN` or `locked`

## Output (printed by the hidden program)
`deposit` → `OK` or `INVALID` · `withdraw` → the returned text · `balance` → the number, or `DENIED` for −1 · `locked` → `yes` or `no`

## Constraints
0 ≤ BALANCE ≤ 10⁶ · −10⁶ ≤ A ≤ 10⁶ · Q ≤ 50

## Example
Input:
```
1234 500
5
withdraw 1111 100
withdraw 1234 100
balance 1234
deposit -5
locked
```
Output:
```
WRONG PIN
OK
400
INVALID
no
```
