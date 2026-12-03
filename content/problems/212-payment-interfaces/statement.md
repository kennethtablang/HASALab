An **interface** is a contract: a list of methods that a class promises to provide. Classes that are otherwise **unrelated** (an invoice, a salary, a subscription) can implement the same interface, and one class can implement **several** interfaces. Code that only needs "something payable" works with all of them.

## The contracts (already declared in the starter)
- `Payable`: `amountDue()` (an integer) and `describe()` (a string)
- `Discountable`: `applyDiscount(percent)`, which returns whether the discount was accepted

## Your task
Implement three classes (round every division down):

| Class | Implements | `amountDue()` | `describe()` |
|---|---|---|---|
| `Invoice(id, quantity, unitPrice)` | `Payable`, `Discountable` | `quantity × unitPrice`, minus the discount | `Invoice <id>: <amountDue>` |
| `Salary(employee, monthly)` | `Payable` only | `monthly − monthly × 12 / 100` (12 % tax) | `Salary for <employee>: <amountDue>` |
| `Subscription(service, monthlyFee, months)` | `Payable`, `Discountable` | `monthlyFee × months`, minus the discount | `Subscription <service> x<months>: <amountDue>` |

**Discount rule:** `applyDiscount(percent)` accepts 1 ≤ percent ≤ 50 and returns `true`. The new percent **replaces** any earlier one, and the amount becomes `gross × (100 − percent) / 100`. Any other percent is ignored and returns `false`.

| Language | Interface | Implementing it |
|---|---|---|
| Java | `interface Payable { … }` | `class Invoice implements Payable, Discountable` |
| C# | `interface IPayable` (C# names interfaces with an `I`) | `class Invoice : IPayable, IDiscountable` |
| C++ | a class with only pure virtual functions | `class Invoice : public Payable, public Discountable` |
| PHP | `interface Payable` | `class Invoice implements Payable, Discountable` |
| Python | an abstract base class (`ABC`) | `class Invoice(Payable, Discountable)` |
| JavaScript | no interfaces: just provide the methods (**duck typing**) | the hidden program checks `typeof x.applyDiscount === 'function'` |

## Input (read by the hidden program)
- Line 1: `N`
- Next `N` lines: `invoice|id|qty|unitPrice`, `salary|employee|monthly` or `subscription|service|fee|months`
- Next line: `Q`
- Next `Q` lines: `discount P`, `total`, `list` or `largest`

## Output (printed by the hidden program)
- `discount P`: offers `P` to every **Discountable** item, then prints `Discount P% accepted by K item(s)`
- `total`: `Total due: <sum of amountDue() of every Payable>`
- `list`: `describe()` of every item
- `largest`: `Largest: ` + `describe()` of the first item with the largest amount due

## Constraints
N ≤ 50 · qty ≤ 1000 · unitPrice ≤ 10 000 · monthly ≤ 10⁶ · fee ≤ 10 000 · months ≤ 36

## Example
Input:
```
3
invoice|INV-001|4|250
salary|Ana|30000
subscription|Netflix|549|3
4
discount 10
list
total
largest
```
Output:
```
Discount 10% accepted by 2 item(s)
Invoice INV-001: 900
Salary for Ana: 26400
Subscription Netflix x3: 1482
Total due: 28782
Largest: Salary for Ana: 26400
```
