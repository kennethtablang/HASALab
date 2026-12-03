class Book {
    constructor(title, author, year) {
        this.title = title;
        this.author = author;
        this.year = year;
    }

    describe() {
        return `${this.title} by ${this.author} (${this.year})`;
    }

    isClassic(currentYear) {
        return currentYear - this.year >= 50;
    }
}
