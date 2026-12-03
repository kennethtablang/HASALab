A clinic gives every patient a numbered ticket. The numbers come from **one counter shared by all tickets**: a **static** field. Each ticket remembers its own number in an ordinary (instance) field.

## Your task
Complete the class `Ticket(holder)`:

- A **static** counter of tickets issued so far, starting at 0.
- The constructor increases the counter and gives the new ticket that number (the first ticket is #1).
- Each ticket keeps its own `number` and `holder`.
- **Static** `issuedCount()` returns the counter.
- **Static** `resetCounter()` sets the counter back to 0 (a new day). Tickets that already exist keep their numbers.

| Language | Members |
|---|---|
| Java, C++, PHP | `getNumber()`, `getHolder()`, `static issuedCount()`, `static resetCounter()` |
| C# | properties `Number`, `Holder`; static property `IssuedCount`; static method `ResetCounter()` |
| Python | attributes `number`, `holder`; a class attribute for the counter; `@staticmethod` `issued_count()` and `reset_counter()` |
| JavaScript | fields `number`, `holder`; `static issuedCount()`, `static resetCounter()` |

## Input (read by the hidden program)
- Line 1: `Q`
- Next `Q` lines: `new <name>`, `count`, `reset` or `info K` (the K-th ticket created, counting from 1)

## Output (printed by the hidden program)
- `new`: `Ticket #<number> issued to <name>`
- `count`: `Issued: <issuedCount>`
- `reset`: `Counter reset`
- `info K`: `Ticket #<number> belongs to <holder>`

## Example
Input:
```
5
new Ana
new Ben Cruz
count
reset
new Carla
```
Output:
```
Ticket #1 issued to Ana
Ticket #2 issued to Ben Cruz
Issued: 2
Counter reset
Ticket #1 issued to Carla
```
