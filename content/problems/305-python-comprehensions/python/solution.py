numbers = list(map(int, input().split()))
words = input().split()

squares = [x * x for x in numbers if x % 2 == 0]
print(" ".join(map(str, squares)) or "-")

lengths = {w: len(w) for w in words if len(w) >= 4}
print(" ".join(f"{w}:{lengths[w]}" for w in sorted(lengths)) or "-")

initials = {w[0] for w in words}
print("".join(sorted(initials)) or "-")

pairs = [f"{a}+{b}" for i, a in enumerate(numbers) for j, b in enumerate(numbers) if i < j and a + b == 10]
print(" ".join(pairs) or "-")

odd_sum = sum(x for x in numbers if x % 2 != 0)
longest = max(len(w) for w in words)
print(f"sum={odd_sum} max={longest}")
