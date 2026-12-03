**Polymorphism** lets one variable of type `Employee` refer to many kinds of employee. Calling `pay()` on it runs the version for that object's **actual** class, chosen at run time (dynamic dispatch). The payroll program never asks which kind of employee it has.

## The base class (already written)
`Employee(name)` has `pay()` returning `0`, `title()` returning `Volunteer`, and
`describe()`, which returns `<name> (<title()>): <pay()>`.

`describe()` is written **once**, in `Employee`, yet it prints the right title and pay for every subclass.

## Your task
Write three subclasses that override `pay()` and `title()`. All amounts are whole pesos; round down every division.

| Class | Constructor | `title()` | `pay()` |
|---|---|---|---|
| `SalariedEmployee` | `(name, monthlySalary)` | `Salaried` | the monthly salary |
| `HourlyEmployee` | `(name, hourlyRate, hours)` | `Hourly` | `rate × hours`, plus **overtime**: each hour above 160 earns an extra half rate (`(hours − 160) × rate / 2`) |
| `CommissionEmployee` | `(name, basePay, sales, percent)` | `Commission` | `basePay + sales × percent / 100` |

In C++ the base methods are `virtual`, so your overrides are used through `Employee*` pointers.

> **Names in your language:** C# uses `Pay()`, `Title()`, `Describe()`.

## Input (read by the hidden program)
- Line 1: `N`
- Next `N` lines, one of:
  - `volunteer|name`
  - `salaried|name|salary`
  - `hourly|name|rate|hours`
  - `commission|name|base|sales|percent`

## Output (printed by the hidden program)
`describe()` for each employee in input order, then:
```
Total payroll: <sum of pay()>
Highest paid: <describe() of the first employee with the largest pay>
```

## Constraints
N ≤ 100 · salary ≤ 10⁶ · rate ≤ 2000 · hours ≤ 300 · sales ≤ 10⁶ · percent ≤ 50

## Example
Input:
```
4
salaried|Ana|30000
hourly|Ben|150|170
commission|Cara|10000|250000|5
volunteer|Dan
```
Output:
```
Ana (Salaried): 30000
Ben (Hourly): 26250
Cara (Commission): 22500
Dan (Volunteer): 0
Total payroll: 78750
Highest paid: Ana (Salaried): 30000
```
