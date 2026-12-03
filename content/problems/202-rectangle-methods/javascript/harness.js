(() => {
    const lines = require('fs').readFileSync(0, 'utf8').split('\n');
    const [w, h] = lines[0].split(' ').map(Number);
    const r = new Rectangle(w, h);
    const out = [];
    for (let i = 0; i < parseInt(lines[1]); i++) {
        const p = lines[2 + i].split(' ');
        if (p[0] === 'area') out.push(r.area());
        else if (p[0] === 'perimeter') out.push(r.perimeter());
        else if (p[0] === 'square') out.push(r.isSquare() ? 'yes' : 'no');
        else if (p[0] === 'scale') { r.scale(Number(p[1])); out.push(`${r.width}x${r.height}`); }
        else if (p[0] === 'fits') out.push(r.canFit(new Rectangle(Number(p[1]), Number(p[2]))) ? 'yes' : 'no');
    }
    console.log(out.join('\n'));
})();
