Summarize sales with PHP's **associative arrays** and **array functions** (`array_sum`, `array_map`, `array_filter`, `array_keys`, `ksort`, `uasort`, `implode`).

## Input
- Line 1: `N`
- Next `N` lines: `category|item|quantity|price`

## Output
1. For each category, in alphabetical order: `<category>: <revenue> (<k> item(s))`, where revenue = Σ quantity × price and `k` is the number of **distinct** items sold in that category
2. `Best seller: <item> (<total quantity>)`: the item with the largest total quantity; ties alphabetically
3. `Over 1000: ` + the categories whose revenue is above 1000, alphabetically and comma-separated, or `none`

## Example
Input:
```
5
Snacks|Chips|10|25
Drinks|Cola|20|30
Snacks|Cookies|5|40
Drinks|Water|30|15
Snacks|Chips|4|25
```
Output:
```
Drinks: 1050 (2 item(s))
Snacks: 550 (2 item(s))
Best seller: Water (30)
Over 1000: Drinks
```
