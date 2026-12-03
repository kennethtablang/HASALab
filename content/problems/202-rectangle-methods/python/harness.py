def _hasa_main():
    import sys
    lines = sys.stdin.read().split("\n")
    w, h = map(int, lines[0].split())
    r = Rectangle(w, h)
    for cmd in lines[2:2 + int(lines[1])]:
        p = cmd.split()
        if p[0] == "area":
            print(r.area())
        elif p[0] == "perimeter":
            print(r.perimeter())
        elif p[0] == "square":
            print("yes" if r.is_square() else "no")
        elif p[0] == "scale":
            r.scale(int(p[1]))
            print(f"{r.width}x{r.height}")
        elif p[0] == "fits":
            print("yes" if r.can_fit(Rectangle(int(p[1]), int(p[2]))) else "no")

_hasa_main()
