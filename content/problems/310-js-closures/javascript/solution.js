function makeCounter(start = 0, step = 1) {
    let current = start;
    return {
        next() { current += step; return current; },
        reset() { current = start; },
        value() { return current; },
    };
}

function once(fn) {
    let called = false;
    let result;
    return (...args) => {
        if (!called) {
            called = true;
            result = fn(...args);
        }
        return result;
    };
}

function memoize(fn) {
    const cache = new Map();
    return arg => {
        if (!cache.has(arg)) cache.set(arg, fn(arg));
        return cache.get(arg);
    };
}
