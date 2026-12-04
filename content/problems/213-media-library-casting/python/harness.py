def _hasa_main():
    import sys
    lines = sys.stdin.read().split("\n")
    n = int(lines[0])
    items = []
    for line in lines[1:1 + n]:
        f = line.split("|")
        if f[0] == "book":
            items.append(Book(f[1], int(f[2])))
        elif f[0] == "movie":
            items.append(Movie(f[1], int(f[2])))
        elif f[0] == "song":
            items.append(Song(f[1], int(f[2]), f[3]))
        else:
            items.append(MediaItem(f[1]))
    for cmd in lines[2 + n:2 + n + int(lines[1 + n])]:
        word, _, rest = cmd.partition(" ")
        if word == "describe":
            print(Library.describe(items[int(rest) - 1]))
        elif word == "pages":
            pages = Library.pages_of(items[int(rest) - 1])
            print("not a book" if pages == -1 else pages)
        elif word == "totals":
            s = Library.total_play_seconds(items)
            print(f"Pages: {Library.total_pages(items)} | Play time: {s // 60} min {s % 60} s")
        elif word == "artist":
            print(f"{Library.count_by_artist(items, rest)} song(s) by {rest}")

_hasa_main()
