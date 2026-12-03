def is_prime(x):
    if x < 2:
        return False
    if x % 2 == 0:
        return x == 2
    d = 3
    while d * d <= x:
        if x % d == 0:
            return False
        d += 2
    return True

a, b = map(int, input().split())
primes = [x for x in range(a, b + 1) if is_prime(x)]
print(len(primes))
print(" ".join(map(str, primes)))
