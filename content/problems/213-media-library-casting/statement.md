The library stores everything as `MediaItem`, its base type. Putting a `Book` in a `MediaItem` variable is an **upcast**, which is always safe and automatic. But `MediaItem` has no `pages`, `minutes` or `artist`. To reach them you must check the object's **real type** and **downcast** it. A wrong downcast is an error, so always check first.

## The classes (already written)
- `MediaItem(title)`
- `Book(title, pages)`, `Movie(title, minutes)` and `Song(title, seconds, artist)`, each a subclass of `MediaItem` with getters for its own data

## Your task
Write the **static** methods of `Library`. Each one receives `MediaItem`s only:

| Method | Returns |
|---|---|
| `describe(item)` | `Book: <title> (<pages> pages)` · `Movie: <title> (<minutes> min)` · `Song: <title> by <artist> (<m>:<ss>)` · for a plain `MediaItem`: `Item: <title>` |
| `pagesOf(item)` | the pages if `item` is a `Book`, otherwise `-1` (never crash) |
| `totalPages(items)` | the total pages of all books |
| `totalPlaySeconds(items)` | `minutes × 60` for every movie plus `seconds` for every song |
| `countByArtist(items, artist)` | how many songs are by `artist` |

| Language | Check the type, then downcast |
|---|---|
| Java | `if (item instanceof Book b) …` (or `(Book) item` after an `instanceof` check) |
| C# | `if (item is Book b) …`, `item as Book` (null if not a Book), or `(Book)item` |
| C++ | `if (auto b = dynamic_cast<const Book*>(item)) …` (`nullptr` if not a Book) |
| PHP / JavaScript | `if ($item instanceof Book)` / `if (item instanceof Book)` |
| Python | `if isinstance(item, Book):` (no cast needed) |

> **Names in your language:** C# uses `Describe`, `PagesOf`, `TotalPages`, `TotalPlaySeconds`, `CountByArtist`. Python uses `describe`, `pages_of`, `total_pages`, `total_play_seconds`, `count_by_artist`.

## Input (read by the hidden program)
- Line 1: `N`
- Next `N` lines: `book|title|pages`, `movie|title|minutes`, `song|title|seconds|artist` or `item|title`
- Next line: `Q`
- Next `Q` lines: `describe K`, `pages K` (`K` = the K-th item, from 1), `totals` or `artist NAME`

## Output (printed by the hidden program)
- `describe K`: `describe(item)`
- `pages K`: the number, or `not a book` for −1
- `totals`: `Pages: <totalPages> | Play time: <s / 60> min <s % 60> s`
- `artist NAME`: `<count> song(s) by NAME`

## Example
Input:
```
3
book|El Filibusterismo|280
song|Tadhana|287|Up Dharma Down
movie|Heneral Luna|118
4
describe 2
pages 1
pages 3
totals
```
Output:
```
Song: Tadhana by Up Dharma Down (4:47)
280
not a book
Pages: 280 | Play time: 122 min 47 s
```
