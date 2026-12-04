**Composition** and **aggregation** build objects out of other objects: a *has-a* relationship, where inheritance is *is-a*.

- A `Cart` **has** `CartItem`s. It creates and owns them, and they mean nothing without it. This is **composition**.
- A `CartItem` **has** a `Product`, and a `Cart` may **have** a `Coupon`. Those objects exist on their own in the store's catalog, and many carts can share them. This is **aggregation**.

## Given
`Product(code, name, price)` and `Coupon(code, percent, minTotal)` with getters.

## Your task
**`CartItem(product, quantity)`**: `getProduct()`, `getQuantity()`, `addQuantity(n)` (n may be negative) and `subtotal()` (`price × quantity`).

**`Cart`**:

| Method | Does |
|---|---|
| `add(product, qty)` | if a line for that product code exists, increases it; otherwise appends a new `CartItem` (lines keep the order they were first added) |
| `remove(code, qty)` | removes up to `qty` of that product; deletes the line when it reaches 0; returns how many were actually removed (0 if the product is not in the cart) |
| `applyCoupon(coupon)` | if `subtotal() ≥ coupon.minTotal`, stores the coupon (replacing any earlier one) and returns `true`; otherwise returns `false` |
| `subtotal()` | the sum of the line subtotals |
| `discount()` | `subtotal × percent / 100` (rounded down) if there is a coupon **and** the subtotal is still ≥ its `minTotal`; otherwise 0 |
| `total()` | `subtotal() − discount()` |
| `itemCount()` | the total quantity of all lines |
| `receipt()` | see below |

**Receipt.** For an empty cart, `receipt()` returns `Cart is empty`. Otherwise it returns one line per item, `<qty> x <name> @ <price> = <line subtotal>`, then:
```
Subtotal: <subtotal>
Coupon <code>: -<discount>      (only when the discount is more than 0)
Total: <total>
```
Return the receipt as **one string** with lines separated by `\n`.

> **Names in your language:** C# uses PascalCase methods (`Add`, `ApplyCoupon`, `Receipt`, …) and properties (`Product`, `Quantity`). Python uses snake_case (`add_quantity`, `apply_coupon`, `item_count`).

## Input (read by the hidden program)
- Line 1: `P`, the number of products. Next `P` lines: `code|name|price`
- Next line: `C`, the number of coupons. Next `C` lines: `code|percent|minTotal`
- Next line: `Q`. Next `Q` lines: `add CODE QTY`, `remove CODE QTY`, `coupon CODE`, `count` or `receipt`

## Output (printed by the hidden program)
- `add`: `Added QTY x NAME`
- `remove`: `Removed <n> x NAME`, or `CODE is not in the cart`
- `coupon`: `Coupon CODE applied` or `Coupon CODE needs at least MIN`
- `count`: `Items: <n>`
- `receipt`: the receipt

## Constraints
price ≤ 10 000 · qty ≤ 100 · the subtotal never exceeds 10 000 000 · percent ≤ 50

## Example
Input:
```
2
PEN|Ballpen|15
NB|Notebook|45
1
SAVE10|10|50
5
add PEN 2
add NB 1
coupon SAVE10
add PEN 1
receipt
```
Output:
```
Added 2 x Ballpen
Added 1 x Notebook
Coupon SAVE10 applied
Added 1 x Ballpen
3 x Ballpen @ 15 = 45
1 x Notebook @ 45 = 45
Subtotal: 90
Coupon SAVE10: -9
Total: 81
```
