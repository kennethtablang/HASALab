(() => {
    const lines = require('fs').readFileSync(0, 'utf8').split('\n');
    const n = parseInt(lines[0]);
    const items = [];
    for (let i = 1; i <= n; i++) {
        const f = lines[i].split('|');
        if (f[0] === 'invoice') items.push(new Invoice(f[1], Number(f[2]), Number(f[3])));
        else if (f[0] === 'salary') items.push(new Salary(f[1], Number(f[2])));
        else items.push(new Subscription(f[1], Number(f[2]), Number(f[3])));
    }
    const payables = items.filter(x => typeof x.amountDue === 'function' && typeof x.describe === 'function');
    const discountables = items.filter(x => typeof x.applyDiscount === 'function');
    const out = [];
    const q = parseInt(lines[n + 1]);
    for (let i = 0; i < q; i++) {
        const p = lines[n + 2 + i].split(' ');
        if (p[0] === 'discount') {
            const accepted = discountables.filter(d => d.applyDiscount(Number(p[1]))).length;
            out.push(`Discount ${p[1]}% accepted by ${accepted} item(s)`);
        } else if (p[0] === 'total') out.push(`Total due: ${payables.reduce((s, x) => s + x.amountDue(), 0)}`);
        else if (p[0] === 'list') payables.forEach(x => out.push(x.describe()));
        else if (p[0] === 'largest') {
            let best = payables[0];
            for (const x of payables) if (x.amountDue() > best.amountDue()) best = x;
            out.push(`Largest: ${best.describe()}`);
        }
    }
    console.log(out.join('\n'));
})();
