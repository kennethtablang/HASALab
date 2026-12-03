class Employee {
    constructor(name) {
        this.name = name;
    }

    pay() { return 0; }
    title() { return 'Volunteer'; }
    describe() { return `${this.name} (${this.title()}): ${this.pay()}`; }
}

class SalariedEmployee extends Employee {
    constructor(name, monthlySalary) {
        super(name);
        this.monthlySalary = monthlySalary;
    }

    // TODO: override pay() and title()
}

class HourlyEmployee extends Employee {
    constructor(name, hourlyRate, hours) {
        super(name);
        this.hourlyRate = hourlyRate;
        this.hours = hours;
    }

    // TODO: override pay() and title()
}

class CommissionEmployee extends Employee {
    constructor(name, basePay, sales, percent) {
        super(name);
        this.basePay = basePay;
        this.sales = sales;
        this.percent = percent;
    }

    // TODO: override pay() and title()
}
