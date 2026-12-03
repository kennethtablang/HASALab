class Ticket:
    # TODO: a class attribute (shared by all tickets) that counts tickets issued

    def __init__(self, holder):
        # TODO: increase the shared counter and take its value as this ticket's number
        self.number = 0
        self.holder = holder

    @staticmethod
    def issued_count():
        # TODO
        return 0

    @staticmethod
    def reset_counter():
        # TODO
        pass
