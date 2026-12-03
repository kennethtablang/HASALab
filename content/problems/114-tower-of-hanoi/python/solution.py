moves = 0

def hanoi(n, source, target, helper):
    global moves
    if n == 0:
        return
    hanoi(n - 1, source, helper, target)
    print(f"Move disk {n} from {source} to {target}")
    moves += 1
    hanoi(n - 1, helper, target, source)

hanoi(int(input()), "A", "C", "B")
print(f"Total moves: {moves}")
