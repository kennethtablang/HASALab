(() => {
    const lines = require('fs').readFileSync(0, 'utf8').split('\n');
    const counters = {};
    let onceRuns = 0;
    const greet = once(x => { onceRuns++; return x; });
    let fibRuns = 0;
    const fib = memoize(n => { fibRuns++; return n < 2 ? n : fib(n - 1) + fib(n - 2); });
    const out = [];
    for (let i = 1; i <= parseInt(lines[0]); i++) {
        const p = lines[i].split(' ');
        if (p[0] === 'counter') counters[p[1]] = makeCounter(Number(p[2]), Number(p[3]));
        else if (p[0] === 'next') out.push(counters[p[1]].next());
        else if (p[0] === 'reset') { counters[p[1]].reset(); out.push(`reset ${p[1]}`); }
        else if (p[0] === 'value') out.push(counters[p[1]].value());
        else if (p[0] === 'once') { const r = greet(p[1]); out.push(`${r} (ran ${onceRuns} time(s))`); }
        else if (p[0] === 'fib') {
            const before = fibRuns;
            const value = fib(Number(p[1]));
            out.push(`fib(${p[1]}) = ${value}, computed ${fibRuns - before} new value(s)`);
        }
    }
    console.log(out.join('\n'));
})();
