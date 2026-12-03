def _hasa_main():
    import inspect
    import sys
    lines = sys.stdin.read().split("\n")
    print("Vehicle is abstract: " + ("yes" if inspect.isabstract(Vehicle) else "no"))
    n = int(lines[0])
    fleet = []
    for line in lines[1:1 + n]:
        f = line.split("|")
        if f[0] == "car":
            fleet.append(Car(f[1], int(f[2]), int(f[3])))
        elif f[0] == "motorcycle":
            fleet.append(Motorcycle(f[1], int(f[2])))
        else:
            fleet.append(Truck(f[1], int(f[2]), int(f[3])))
    by_plate = {v.plate: v for v in fleet}
    for cmd in lines[2 + n:2 + n + int(lines[1 + n])]:
        p = cmd.split()
        if p[0] == "quote":
            print(by_plate[p[1]].quote(int(p[2])))
        elif p[0] == "rent":
            print(f"Rented {p[1]}" if by_plate[p[1]].rent() else f"{p[1]} is not available")
        elif p[0] == "return":
            print(f"Returned {p[1]}" if by_plate[p[1]].give_back() else f"{p[1]} was not rented")
        elif p[0] == "available":
            free = [v.plate for v in fleet if v.is_available()]
            print("Available: " + (", ".join(free) if free else "none"))
        elif p[0] == "cheapest":
            days = int(p[1])
            best = None
            for v in fleet:
                if v.is_available() and (best is None or v.rental_cost(days) < best.rental_cost(days)):
                    best = v
            print("Cheapest: " + (best.quote(days) if best else "none"))

_hasa_main()
