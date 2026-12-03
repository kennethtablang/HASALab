class Clock {
    constructor(hours = 0, minutes = 0, seconds = 0) {
        this.total = (hours * 3600 + minutes * 60 + seconds) % 86400;
    }

    tick(seconds) {
        this.total = (this.total + seconds) % 86400;
    }

    format() {
        const two = n => String(n).padStart(2, '0');
        return `${two(Math.floor(this.total / 3600))}:${two(Math.floor(this.total % 3600 / 60))}:${two(this.total % 60)}`;
    }
}
