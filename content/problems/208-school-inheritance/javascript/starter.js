class Person {
    constructor(name, age) {
        this.name = name;
        this.age = age;
    }

    introduce() {
        // TODO
        return "";
    }

    birthday() {
        // TODO
    }
}

class Student extends Person {
    constructor(name, age, course, yearLevel) {
        super(name, age);
        // TODO: store only what a Person doesn't already have
    }

    study() {
        // TODO
        return "";
    }

    promote() {
        // TODO
        return false;
    }
}

class Teacher extends Person {
    constructor(name, age, subject) {
        super(name, age);
        // TODO
    }

    teach() {
        // TODO
        return "";
    }
}
