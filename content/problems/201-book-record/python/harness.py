def _hasa_main():
    import sys
    lines = sys.stdin.read().split("\n")
    current = int(lines[0])
    for line in lines[2:2 + int(lines[1])]:
        title, author, year = line.split("|")
        book = Book(title, author, int(year))
        print(book.describe() + (" [classic]" if book.is_classic(current) else ""))

_hasa_main()
