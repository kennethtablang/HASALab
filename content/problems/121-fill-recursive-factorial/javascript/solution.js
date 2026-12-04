function factorial(n) {
    if (n <= 1) {
        return 1;
    }
    return n * factorial(n - 1);
}

const n = Number(require('fs').readFileSync(0, 'utf8').trim());
console.log(factorial(n));
