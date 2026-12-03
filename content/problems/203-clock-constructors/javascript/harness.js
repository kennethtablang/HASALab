(() => {
    const lines = require('fs').readFileSync(0, 'utf8').split('\n');
    let clock = new Clock();
    const out = [];
    for (let i = 1; i <= parseInt(lines[0]); i++) {
        const [cmd, ...rest] = lines[i].split(' ');
        const args = rest.map(Number);
        if (cmd === 'tick') clock.tick(args[0]);
        else clock = new Clock(...args);
        out.push(clock.format());
    }
    console.log(out.join('\n'));
})();
