def _hasa_main():
    import sys
    lines = sys.stdin.read().split("\n")
    staff = []
    for line in lines[1:1 + int(lines[0])]:
        f = line.split("|")
        if f[0] == "salaried":
            staff.append(SalariedEmployee(f[1], int(f[2])))
        elif f[0] == "hourly":
            staff.append(HourlyEmployee(f[1], int(f[2]), int(f[3])))
        elif f[0] == "commission":
            staff.append(CommissionEmployee(f[1], int(f[2]), int(f[3]), int(f[4])))
        else:
            staff.append(Employee(f[1]))
    best = staff[0]
    for e in staff:
        print(e.describe())
        if e.pay() > best.pay():
            best = e
    print(f"Total payroll: {sum(e.pay() for e in staff)}")
    print(f"Highest paid: {best.describe()}")

_hasa_main()
