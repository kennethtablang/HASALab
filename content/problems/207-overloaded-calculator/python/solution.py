class Calculator:
    def add(self, *args):
        if len(args) == 1:
            return sum(args[0])
        result = args[0]
        for value in args[1:]:
            result += value
        return result

    def describe(self, value):
        if isinstance(value, list):
            return f"list of {len(value)} numbers, total {self.add(value)}"
        if isinstance(value, str):
            return f'text "{value}" ({len(value)} chars)'
        return f"integer {value}"
