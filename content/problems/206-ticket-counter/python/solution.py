class Ticket:
    _count = 0

    def __init__(self, holder):
        Ticket._count += 1
        self.number = Ticket._count
        self.holder = holder

    @staticmethod
    def issued_count():
        return Ticket._count

    @staticmethod
    def reset_counter():
        Ticket._count = 0
