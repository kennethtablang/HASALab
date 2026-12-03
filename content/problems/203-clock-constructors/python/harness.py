def _hasa_main():
    import sys
    lines = sys.stdin.read().split("\n")
    clock = None
    for cmd in lines[1:1 + int(lines[0])]:
        p = cmd.split()
        if p[0] == "clock":
            clock = Clock(*map(int, p[1:]))
        else:
            clock.tick(int(p[1]))
        print(clock.format())

_hasa_main()
