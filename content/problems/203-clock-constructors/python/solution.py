class Clock:
    def __init__(self, hours=0, minutes=0, seconds=0):
        self.total = (hours * 3600 + minutes * 60 + seconds) % 86400

    def tick(self, seconds):
        self.total = (self.total + seconds) % 86400

    def format(self):
        return f"{self.total // 3600:02d}:{self.total % 3600 // 60:02d}:{self.total % 60:02d}"
