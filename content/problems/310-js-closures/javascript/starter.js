function makeCounter(start = 0, step = 1) {
    // TODO: keep the current value in a local variable that the returned methods close over
    return { next() { return 0; }, reset() {}, value() { return 0; } };
}

function once(fn) {
    // TODO
    return fn;
}

function memoize(fn) {
    // TODO
    return fn;
}
