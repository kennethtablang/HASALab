class Person {
    constructor(name, age) {
        this.name = name;
        this.age = age;
    }

    introduce() {
        return `Hi, I'm ${this.name}, ${this.age} years old.`;
    }

    birthday() {
        this.age++;
    }
}

class Student extends Person {
    constructor(name, age, course, yearLevel) {
        super(name, age);
        this.course = course;
        this.yearLevel = yearLevel;
    }

    study() {
        return `${this.name} is studying ${this.course}.`;
    }

    promote() {
        if (this.yearLevel >= 4) return false;
        this.yearLevel++;
        return true;
    }
}

class Teacher extends Person {
    constructor(name, age, subject) {
        super(name, age);
        this.subject = subject;
    }

    teach() {
        return `${this.name} teaches ${this.subject}.`;
    }
}
