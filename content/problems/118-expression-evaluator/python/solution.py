class Parser:
    def __init__(self, text):
        self.s = text.replace(" ", "")
        self.i = 0

    def peek(self):
        return self.s[self.i] if self.i < len(self.s) else ""

    def expression(self):
        value = self.term()
        while self.peek() in ("+", "-") and self.peek():
            op = self.s[self.i]; self.i += 1
            rhs = self.term()
            value = value + rhs if op == "+" else value - rhs
        return value

    def term(self):
        value = self.factor()
        while self.peek() in ("*", "/") and self.peek():
            op = self.s[self.i]; self.i += 1
            rhs = self.factor()
            if op == "*":
                value *= rhs
            else:
                if rhs == 0:
                    raise ZeroDivisionError
                q = abs(value) // abs(rhs)
                value = q if (value < 0) == (rhs < 0) else -q
        return value

    def factor(self):
        if self.peek() == "(":
            self.i += 1
            value = self.expression()
            self.i += 1  # ')'
            return value
        start = self.i
        while self.peek().isdigit():
            self.i += 1
        return int(self.s[start:self.i])

for _ in range(int(input())):
    try:
        print(Parser(input()).expression())
    except ZeroDivisionError:
        print("Error")
