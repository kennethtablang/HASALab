**Encapsulation** means hiding an object's data and changing it only through methods that keep it valid. A `Product` must never have a negative price or stock, whatever the rest of the program does.

## Your task
Complete the class `Product(name, price, stock)` (price in whole pesos):

- **Name:** read-only. It is stored trimmed of leading and trailing spaces; a blank name becomes `Unnamed`.
- **Price and stock:** readable and settable, but a **negative value is ignored**: the old value stays. The constructor must apply the same rule (start from 0 and use your setters).
- `applyDiscount(percent)`: for 1 ≤ percent ≤ 90, sets `price = price × (100 − percent) / 100`, rounded down; any other percent is ignored.
- `sell(qty)`: if `0 < qty ≤ stock`, removes `qty` from the stock and returns `true`; otherwise returns `false`.

| Language | Reading and writing the data |
|---|---|
| Java, C++, PHP | `getName()`, `getPrice()`, `setPrice(v)`, `getStock()`, `setStock(v)` |
| C# | properties `Name` (get only), `Price` and `Stock` (validating `set`); methods `ApplyDiscount`, `Sell` |
| Python | `@property` `name`, `price` and `stock`, with `@price.setter` / `@stock.setter`; methods `apply_discount`, `sell` |
| JavaScript | private `#fields` with `get` / `set` accessors `name`, `price` and `stock` |

## Input (read by the hidden program)
- Line 1: `name|price|stock`
- Line 2: `Q`
- Next `Q` lines: `price P`, `stock S`, `discount D`, `sell N` or `show`

## Output (printed by the hidden program)
- `sell N`: `Sold N` or `Cannot sell N`
- `show`: `<name>: price <price>, stock <stock>`
- the other commands print nothing

## Example
Input:
```
  Ballpen |15|-4
5
show
stock 10
price -1
sell 3
show
```
Output:
```
Ballpen: price 15, stock 0
Sold 3
Ballpen: price 15, stock 7
```
