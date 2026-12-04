class Vector:
    def __init__(self, *components):
        self._c = list(components)

    def __repr__(self):
        return f"Vector({', '.join(map(str, self._c))})"

    def __str__(self):
        return f"<{', '.join(map(str, self._c))}>"

    def __len__(self):
        return len(self._c)

    def __getitem__(self, index):
        return self._c[index]

    def _check(self, other):
        if len(self) != len(other):
            raise ValueError("dimension mismatch")

    def __add__(self, other):
        self._check(other)
        return Vector(*(a + b for a, b in zip(self._c, other._c)))

    def __sub__(self, other):
        self._check(other)
        return Vector(*(a - b for a, b in zip(self._c, other._c)))

    def __mul__(self, other):
        if isinstance(other, Vector):
            self._check(other)
            return sum(a * b for a, b in zip(self._c, other._c))
        return Vector(*(a * other for a in self._c))

    def __rmul__(self, other):
        return self * other

    def __neg__(self):
        return Vector(*(-a for a in self._c))

    def __eq__(self, other):
        return isinstance(other, Vector) and self._c == other._c

    def __bool__(self):
        return any(self._c)
