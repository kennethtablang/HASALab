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

    pay() { return this.monthlySalary; }
    title() { return 'Salaried'; }
}

class HourlyEmployee extends Employee {
    constructor(name, hourlyRate, hours) {
        super(name);
        this.hourlyRate = hourlyRate;
        this.hours = hours;
    }

    pay() { return this.hourlyRate * this.hours + Math.floor(Math.max(0, this.hours - 160) * this.hourlyRate / 2); }
    title() { return 'Hourly'; }
}

class CommissionEmployee extends Employee {
    constructor(name, basePay, sales, percent) {
        super(name);
        this.basePay = basePay;
        this.sales = sales;
        this.percent = percent;
    }

    pay() { return this.basePay + Math.floor(this.sales * this.percent / 100); }
    title() { return 'Commission'; }
}
