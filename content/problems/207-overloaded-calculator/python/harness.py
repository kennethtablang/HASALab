def _hasa_main():
    import sys
    lines = sys.stdin.read().split("\n")
    calc = Calculator()
    for cmd in lines[1:1 + int(lines[0])]:
        p = cmd.split(" ")
        if p[0] == "add":
            print(calc.add(*map(int, p[1:])))
        elif p[0] == "join":
            print(calc.add(p[1], p[2]))
        elif p[0] == "sum":
            print(calc.add(list(map(int, p[2:2 + int(p[1])]))))
        elif p[1] == "int":
            print(calc.describe(int(p[2])))
        elif p[1] == "text":
            print(calc.describe(cmd[len("describe text "):]))
        else:
            print(calc.describe(list(map(int, p[3:3 + int(p[2])]))))

_hasa_main()
