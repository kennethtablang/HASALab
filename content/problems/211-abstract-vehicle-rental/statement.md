An **abstract class** is a class you can't create objects of. It holds what its subclasses share and declares **abstract methods** with no body, which every **concrete** subclass must implement. "A vehicle" is abstract: what you actually rent is a car, a motorcycle or a truck.

## Your task
1. Make `Vehicle(plate, dailyRate)` **abstract**, and make `kind()` and `rentalCost(days)` **abstract methods**. The starter has them as ordinary methods; the hidden program **checks** that `Vehicle` is really abstract.
2. Finish `quote(days)` in `Vehicle`. It returns `<kind()> <plate>: <days> day(s) = <rentalCost(days)>`. This concrete method calls the abstract ones (a *template method*).
3. Implement the three **concrete** subclasses (round every division down):

| Class | `kind()` | `rentalCost(days)` |
|---|---|---|
| `Car(plate, dailyRate, seats)` | `Car` | `dailyRate × days`, with 10 % off (`× 90 / 100`) when `days ≥ 7` |
| `Motorcycle(plate, dailyRate)` | `Motorcycle` | `dailyRate × days + 50` (helmet fee) |
| `Truck(plate, dailyRate, tons)` | `Truck` | `dailyRate × days + 100 × tons` |

`rent()`, `giveBack()` and `isAvailable()` are already written in `Vehicle`.

| Language | Abstract class | Abstract method |
|---|---|---|
| Java | `abstract class Vehicle` | `public abstract int rentalCost(int days);` |
| C# | `abstract class Vehicle` | `public abstract int RentalCost(int days);` (subclasses use `override`) |
| C++ | a class with at least one pure virtual function | `virtual int rentalCost(int days) const = 0;` |
| PHP | `abstract class Vehicle` | `abstract public function rentalCost(int $days): int;` |
| Python | `class Vehicle(ABC)` | `@abstractmethod` |
| JavaScript | no keyword: the constructor throws if `new.target === Vehicle` | the method throws an `Error` |

## Input (read by the hidden program)
- Line 1: `N`
- Next `N` lines: `car|PLATE|rate|seats`, `motorcycle|PLATE|rate` or `truck|PLATE|rate|tons`
- Next line: `Q`
- Next `Q` lines: `quote PLATE D`, `rent PLATE`, `return PLATE`, `available` or `cheapest D`

## Output (printed by the hidden program)
- First: `Vehicle is abstract: yes` (or `no`)
- `quote`: `quote(D)`
- `rent`: `Rented PLATE` or `PLATE is not available`
- `return`: `Returned PLATE` or `PLATE was not rented`
- `available`: `Available: ` followed by the available plates in input order, comma-separated, or `none`
- `cheapest D`: `Cheapest: ` + `quote(D)` of the cheapest **available** vehicle (the first one on a tie), or `none`

## Example
Input:
```
3
car|ABC-123|1500|5
motorcycle|MC-77|500
truck|TRK-9|3000|4
4
quote ABC-123 7
rent ABC-123
cheapest 2
available
```
Output:
```
Vehicle is abstract: yes
Car ABC-123: 7 day(s) = 9450
Rented ABC-123
Cheapest: Motorcycle MC-77: 2 day(s) = 1050
Available: MC-77, TRK-9
```
