for _ in range(int(input())):
    cleaned = [ch.lower() for ch in input() if ch.isascii() and ch.isalnum()]
    print("YES" if cleaned == cleaned[::-1] else "NO")
