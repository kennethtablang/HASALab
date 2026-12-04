Instead of returning error codes, a `Bank` **throws exceptions**, and each kind of failure has its own **exception class** carrying the data the caller needs. The hidden program catches them **by type**, from most specific to most general.

## Your task
**1. Exception hierarchy**

| Class | Extends | Carries |
|---|---|---|
| `BankException` | the language's base exception | a message |
| `InsufficientFundsException(accountId, shortfall)` | `BankException` | `getAccountId()`, `getShortfall()` |
| `AccountNotFoundException(accountId)` | `BankException` | `getAccountId()` |
| `InvalidAmountException(amount)` | `BankException` | `getAmount()` |

**2. `Bank`**: accounts by ID, each with an integer balance. Check the conditions **in this order** and throw the first one that fails:

| Method | Checks, in order |
|---|---|
| `open(id, initial)` | `initial < 0` → InvalidAmount · ID already used → `BankException("Account <id> already exists")` |
| `deposit(id, amount)` | `amount ≤ 0` → InvalidAmount · unknown ID → AccountNotFound |
| `withdraw(id, amount)` | `amount ≤ 0` → InvalidAmount · unknown ID → AccountNotFound · `amount > balance` → InsufficientFunds (`shortfall = amount − balance`) |
| `transfer(from, to, amount)` | `amount ≤ 0` → InvalidAmount · unknown `from`, then unknown `to` → AccountNotFound · `from == to` → `BankException("Cannot transfer to the same account")` · not enough money → InsufficientFunds on `from` |
| `balance(id)` | unknown ID → AccountNotFound |
| `total()` | the sum of all balances (never throws) |

A failed operation must change **nothing**.

| Language | Notes |
|---|---|
| Java | `BankException extends Exception`: a **checked** exception, so every `Bank` method declares `throws BankException` |
| C# | `: Exception`; data as properties `AccountId`, `Shortfall`, `Amount`; methods `Open`, `Deposit`, `Withdraw`, `Transfer`, `Balance`, `Total` |
| C++ | `BankException : public std::runtime_error`; the hidden program catches by `const&` |
| Python | Python names these `…Error`: `BankError`, `InsufficientFundsError`, `AccountNotFoundError`, `InvalidAmountError`, with attributes `account_id`, `shortfall`, `amount` |
| JavaScript | `class BankError extends Error`, and so on, with properties `accountId`, `shortfall`, `amount` |
| PHP | `BankException extends Exception` |

## Input (read by the hidden program)
- Line 1: `Q`
- Next `Q` lines: `open ID AMOUNT`, `deposit ID AMOUNT`, `withdraw ID AMOUNT`, `transfer FROM TO AMOUNT` or `balance ID`

## Output (printed by the hidden program)
On success:
- `open`: `Opened <id> with <initial>`
- `deposit`, `withdraw`, `balance`: `<id>: <balance>`
- `transfer`: `<from>: <balance>, <to>: <balance>`

On failure, the exception caught:
- InsufficientFunds: `Error: insufficient funds in <id> (short by <shortfall>)`
- AccountNotFound: `Error: no account <id>`
- InvalidAmount: `Error: invalid amount <amount>`
- any other `BankException`: `Error: <message>`

At the end: `Total in bank: <total()>`

## Example
Input:
```
5
open ANA 500
open BEN 0
transfer ANA BEN 700
transfer ANA CARL 100
withdraw BEN -5
```
Output:
```
Opened ANA with 500
Opened BEN with 0
Error: insufficient funds in ANA (short by 200)
Error: no account CARL
Error: invalid amount -5
Total in bank: 500
```
