n = int(input())
a = list(map(int, input().split()))
k = int(input()) % n
print(" ".join(map(str, a[::-1])))
rotated = a[n - k:] + a[:n - k]
print(" ".join(map(str, rotated)))
