def _hasa_main():
    import sys
    lines = sys.stdin.read().split("\n")
    people = []
    for cmd in lines[1:1 + int(lines[0])]:
        kind, _, rest = cmd.partition(" ")
        f = rest.split("|")
        if kind == "person":
            p = Person(f[0], int(f[1]))
            people.append(p)
            print(p.introduce())
        elif kind == "student":
            s = Student(f[0], int(f[1]), f[2], int(f[3]))
            people.append(s)
            print(s.introduce())
            print(s.study())
        elif kind == "teacher":
            t = Teacher(f[0], int(f[1]), f[2])
            people.append(t)
            print(t.introduce())
            print(t.teach())
        elif kind == "promote":
            s = people[int(rest) - 1]
            print(f"{s.name} is now in year {s.year_level}" if s.promote() else f"{s.name} is ready to graduate")
        elif kind == "birthday":
            for p in people:
                p.birthday()
            print("Ages: " + ", ".join(f"{p.name} {p.age}" for p in people))

_hasa_main()
