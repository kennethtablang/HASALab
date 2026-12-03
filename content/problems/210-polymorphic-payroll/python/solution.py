class Employee:
    def __init__(self, name):
        self.name = name

    def pay(self):
        return 0

    def title(self):
        return "Volunteer"

    def describe(self):
        return f"{self.name} ({self.title()}): {self.pay()}"


class SalariedEmployee(Employee):
    def __init__(self, name, monthly_salary):
        super().__init__(name)
        self.monthly_salary = monthly_salary

    def pay(self):
        return self.monthly_salary

    def title(self):
        return "Salaried"


class HourlyEmployee(Employee):
    def __init__(self, name, hourly_rate, hours):
        super().__init__(name)
        self.hourly_rate = hourly_rate
        self.hours = hours

    def pay(self):
        overtime = max(0, self.hours - 160)
        return self.hourly_rate * self.hours + overtime * self.hourly_rate // 2

    def title(self):
        return "Hourly"


class CommissionEmployee(Employee):
    def __init__(self, name, base_pay, sales, percent):
        super().__init__(name)
        self.base_pay = base_pay
        self.sales = sales
        self.percent = percent

    def pay(self):
        return self.base_pay + self.sales * self.percent // 100

    def title(self):
        return "Commission"
