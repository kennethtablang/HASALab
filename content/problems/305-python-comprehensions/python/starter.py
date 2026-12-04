numbers = list(map(int, input().split()))
words = input().split()

# TODO: 1. squares of the even numbers
squares = []
print(" ".join(map(str, squares)) or "-")

# TODO: 2. a dict comprehension {word: len(word)} for words with 4+ letters
lengths = {}
print(" ".join(f"{w}:{lengths[w]}" for w in sorted(lengths)) or "-")

# TODO: 3. a set comprehension of first letters
initials = set()
print("".join(sorted(initials)) or "-")

# TODO: 4. a nested comprehension over enumerate(numbers)
pairs = []
print(" ".join(pairs) or "-")

# TODO: 5. generator expressions inside sum() and max()
odd_sum = 0
longest = 0
print(f"sum={odd_sum} max={longest}")
