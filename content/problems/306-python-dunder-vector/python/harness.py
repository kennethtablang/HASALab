def _hasa_main():
    import sys
    lines = sys.stdin.read().split("\n")
    env = {}
    for cmd in lines[1:1 + int(lines[0])]:
        p = cmd.split()
        try:
            op = p[0]
            if op == "let":
                env[p[1]] = Vector(*map(int, p[2:]))
            elif op == "add":
                print(env[p[1]] + env[p[2]])
            elif op == "sub":
                print(env[p[1]] - env[p[2]])
            elif op == "dot":
                print(env[p[1]] * env[p[2]])
            elif op == "scale":
                print(env[p[1]] * int(p[2]))
            elif op == "rscale":
                print(int(p[1]) * env[p[2]])
            elif op == "neg":
                print(-env[p[1]])
            elif op == "eq":
                print(env[p[1]] == env[p[2]])
            elif op == "len":
                print(len(env[p[1]]))
            elif op == "bool":
                print(bool(env[p[1]]))
            elif op == "item":
                print(env[p[1]][int(p[2])])
            elif op == "repr":
                print(repr(env[p[1]]))
            elif op == "str":
                print(str(env[p[1]]))
        except ValueError as e:
            print(f"error: {e}")

_hasa_main()
