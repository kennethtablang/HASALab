r, c = map(int, input().split())
m = [list(map(int, input().split())) for _ in range(r)]
top, bottom, left, right = 0, r - 1, 0, c - 1
out = []
while top <= bottom and left <= right:
    for j in range(left, right + 1):
        out.append(m[top][j])
    for i in range(top + 1, bottom + 1):
        out.append(m[i][right])
    if top < bottom:
        for j in range(right - 1, left - 1, -1):
            out.append(m[bottom][j])
    if left < right:
        for i in range(bottom - 1, top, -1):
            out.append(m[i][left])
    top, bottom, left, right = top + 1, bottom - 1, left + 1, right - 1
print(" ".join(map(str, out)))
