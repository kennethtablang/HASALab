def grade(score):
    if score < 0 or score > 100:
        return "Invalid"
    if score >= 97: return "1.00"
    if score >= 94: return "1.25"
    if score >= 91: return "1.50"
    if score >= 88: return "1.75"
    if score >= 85: return "2.00"
    if score >= 82: return "2.25"
    if score >= 79: return "2.50"
    if score >= 76: return "2.75"
    if score == 75: return "3.00"
    return "5.00"

for _ in range(int(input())):
    print(grade(int(input())))
