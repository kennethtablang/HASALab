def permute(prefix, remaining):
    if not remaining:
        print(prefix)
        return
    for i, ch in enumerate(remaining):
        permute(prefix + ch, remaining[:i] + remaining[i + 1:])

permute("", "".join(sorted(input().strip())))
