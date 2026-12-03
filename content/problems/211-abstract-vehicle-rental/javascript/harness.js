(() => {
    const lines = require('fs').readFileSync(0, 'utf8').split('\n');
    const out = [];
    let isAbstract = false;
    try { new Vehicle('TEST', 1); } catch (e) { isAbstract = true; }
    out.push('Vehicle is abstract: ' + (isAbstract ? 'yes' : 'no'));
    const n = parseInt(lines[0]);
    const fleet = [];
    for (let i = 1; i <= n; i++) {
        const f = lines[i].split('|');
        if (f[0] === 'car') fleet.push(new Car(f[1], Number(f[2]), Number(f[3])));
        else if (f[0] === 'motorcycle') fleet.push(new Motorcycle(f[1], Number(f[2])));
        else fleet.push(new Truck(f[1], Number(f[2]), Number(f[3])));
    }
    const find = plate => fleet.find(v => v.plate === plate);
    const q = parseInt(lines[n + 1]);
    for (let i = 0; i < q; i++) {
        const p = lines[n + 2 + i].split(' ');
        if (p[0] === 'quote') out.push(find(p[1]).quote(Number(p[2])));
        else if (p[0] === 'rent') out.push(find(p[1]).rent() ? `Rented ${p[1]}` : `${p[1]} is not available`);
        else if (p[0] === 'return') out.push(find(p[1]).giveBack() ? `Returned ${p[1]}` : `${p[1]} was not rented`);
        else if (p[0] === 'available') {
            const free = fleet.filter(v => v.isAvailable()).map(v => v.plate);
            out.push('Available: ' + (free.length ? free.join(', ') : 'none'));
        } else if (p[0] === 'cheapest') {
            const days = Number(p[1]);
            let best = null;
            for (const v of fleet)
                if (v.isAvailable() && (best === null || v.rentalCost(days) < best.rentalCost(days))) best = v;
            out.push('Cheapest: ' + (best ? best.quote(days) : 'none'));
        }
    }
    console.log(out.join('\n'));
})();
