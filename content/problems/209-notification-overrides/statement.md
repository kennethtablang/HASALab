**Overriding** replaces an inherited method with a new version in a subclass. The base class `Notification` is finished. Write three subclasses that override its methods **following the rules of overriding**.

## The base class (already written)
`Notification(recipient, message)` has:
- `channel()`, which returns `NOTE`
- `formatMessage(text)`, which returns `text` unchanged
- `cost()`, which returns `0`
- `send()`, which returns `[<channel()>] to <recipient>: <formatMessage(message)>`

`send()` is **final** and must not be overridden. Because it calls `channel()` and `formatMessage()`, your overrides change what it sends.

## Your task
| Class | Extends | `channel()` | `formatMessage(text)` | `cost()` |
|---|---|---|---|---|
| `EmailNotification` | `Notification` | `EMAIL` | the parent's result + ` -- sent via HASA Mail` | `1` |
| `SmsNotification` | `Notification` | `SMS` | the parent's result; if longer than 20 characters, its first 17 characters + `...` | `(length of the original message + 19) / 20`, integer division (one credit per 20 characters) |
| `UrgentSms` | `SmsNotification` | `URGENT SMS` | the **parent's** (`SmsNotification`'s) result for the text in UPPER CASE | **twice** the parent's cost |

## Rules of overriding
1. **Same signature:** same name, same parameter types and a compatible return type. A different parameter list is an *overload*, not an override, and `send()` will never call it.
2. **Don't reduce visibility:** a `public` method stays `public`.
3. **Mark the override** so the compiler checks rule 1: `@Override` in Java, `override` in C# and C++, `#[\Override]` in PHP 8.3.
4. **Only overridable methods can be overridden:** they must be `virtual` in C# and C++. `final` (Java, PHP), `sealed` (C#) and non-virtual methods (C#, C++) can't be.
5. **Reuse the parent's version** with `super.formatMessage(…)`, `base.FormatMessage(…)`, `SmsNotification::formatMessage(…)`, `parent::formatMessage(…)` or `super().format_message(…)`.

> **Names in your language:** C# uses `Channel()`, `FormatMessage()`, `Cost()`, `Send()`. Python uses `channel()`, `format_message()`, `cost()`, `send()`.

## Input (read by the hidden program)
- Line 1: `N`
- Next `N` lines: `kind|recipient|message`, where kind is `note`, `email`, `sms` or `urgent`

## Output (printed by the hidden program)
For each notification: `send()` followed by ` (cost <cost()>)`. Then `Total cost: <sum>`.

## Example
Input:
```
3
email|ana@hasa.edu|Quiz moved to Friday
sms|09171234567|Your code passed all tests!
urgent|09181234567|Server room is on fire
```
Output:
```
[EMAIL] to ana@hasa.edu: Quiz moved to Friday -- sent via HASA Mail (cost 1)
[SMS] to 09171234567: Your code passed all... (cost 2)
[URGENT SMS] to 09181234567: SERVER ROOM IS ON ... (cost 4)
Total cost: 7
```
