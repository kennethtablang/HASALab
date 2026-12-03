text = input()
vowels = consonants = others = 0
for ch in text:
    if ch in "aeiouAEIOU":
        vowels += 1
    elif ("a" <= ch <= "z") or ("A" <= ch <= "Z"):
        consonants += 1
    else:
        others += 1
print(f"Vowels: {vowels}")
print(f"Consonants: {consonants}")
print(f"Others: {others}")
