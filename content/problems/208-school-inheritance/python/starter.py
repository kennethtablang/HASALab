class Person:
    def __init__(self, name, age):
        self.name = name
        self.age = age

    def introduce(self):
        # TODO
        return ""

    def birthday(self):
        # TODO
        pass


class Student(Person):
    def __init__(self, name, age, course, year_level):
        super().__init__(name, age)
        # TODO: store only what a Person doesn't already have
        self.course = ""
        self.year_level = 0

    def study(self):
        # TODO
        return ""

    def promote(self):
        # TODO
        return False


class Teacher(Person):
    def __init__(self, name, age, subject):
        super().__init__(name, age)
        # TODO
        self.subject = ""

    def teach(self):
        # TODO
        return ""
