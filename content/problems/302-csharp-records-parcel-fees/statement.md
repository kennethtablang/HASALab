Model parcels as a **record** and compute their shipping fees with a **switch expression** using **relational and property patterns**. Records also give you **value equality** for free: two records with the same values are `==`.

## Fee rules
`record Parcel(string Id, int Grams, string Zone, bool Fragile)`

1. **Weight fee:** ≤ 500 g → 60 · ≤ 1000 g → 90 · ≤ 3000 g → 150 · above 3000 g → 150 + 50 for every **started** kilogram above 3000 g (3001 g → 200, 4000 g → 200, 4001 g → 250).
2. **Zone fee:** `Metro` +0 · `Luzon` +40 · `Visayas` +80 · `Mindanao` +100 · any other zone is unsupported.
3. **Fragile:** +30.

## Input
- Line 1: `N`
- Next `N` lines: `id|grams|zone|fragile`, where fragile is `yes` or `no`

## Output
- For each parcel: `<id>: <fee>`, or `<id>: unsupported zone <zone>`
- `Total: <sum of the supported fees>`
- `Duplicates: <k>`: how many parcels are **equal** (all four values) to an earlier parcel. Use record equality.

## Example
Input:
```
4
P1|500|Metro|no
P2|3001|Visayas|yes
P3|1200|Cebu|no
P1|500|Metro|no
```
Output:
```
P1: 60
P2: 310
P3: unsupported zone Cebu
P1: 60
Total: 430
Duplicates: 1
```
