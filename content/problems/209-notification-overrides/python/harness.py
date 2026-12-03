def _hasa_main():
    import sys
    lines = sys.stdin.read().split("\n")
    kinds = {"note": Notification, "email": EmailNotification, "sms": SmsNotification, "urgent": UrgentSms}
    items = []
    for line in lines[1:1 + int(lines[0])]:
        kind, recipient, message = line.split("|")
        items.append(kinds[kind](recipient, message))
    total = 0
    for n in items:
        print(f"{n.send()} (cost {n.cost()})")
        total += n.cost()
    print(f"Total cost: {total}")

_hasa_main()
