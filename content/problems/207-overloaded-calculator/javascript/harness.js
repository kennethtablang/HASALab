(() => {
    const lines = require('fs').readFileSync(0, 'utf8').split('\n');
    const calc = new Calculator();
    const out = [];
    for (let i = 1; i <= parseInt(lines[0]); i++) {
        const line = lines[i];
        const p = line.split(' ');
        if (p[0] === 'add') out.push(calc.add(...p.slice(1).map(Number)));
        else if (p[0] === 'join') out.push(calc.add(p[1], p[2]));
        else if (p[0] === 'sum') out.push(calc.add(p.slice(2, 2 + Number(p[1])).map(Number)));
        else if (p[1] === 'int') out.push(calc.describe(Number(p[2])));
        else if (p[1] === 'text') out.push(calc.describe(line.slice('describe text '.length)));
        else out.push(calc.describe(p.slice(3, 3 + Number(p[2])).map(Number)));
    }
    console.log(out.join('\n'));
})();
