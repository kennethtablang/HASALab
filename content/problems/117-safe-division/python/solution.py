def parse(token):
    digits = token[1:] if token.startswith("-") else token
    if not (1 <= len(digits) <= 10 and digits.isdigit() and digits.isascii()):
        raise ValueError("invalid number")
    value = int(token)
    if abs(value) > 10**9:
        raise ValueError("invalid number")
    return value

for _ in range(int(input())):
    a_text, b_text = input().split()
    try:
        a, b = parse(a_text), parse(b_text)
        if b == 0:
            raise ZeroDivisionError
        q = abs(a) // abs(b) * (1 if (a < 0) == (b < 0) else -1)
        print(q, a - q * b)
    except ValueError:
        print("Error: invalid number")
    except ZeroDivisionError:
        print("Error: division by zero")
