t = int(input())
for _ in range(t):
    s = int(input())
    print(f"{s // 3600} h {s % 3600 // 60} m {s % 60} s")
