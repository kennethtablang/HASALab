(() => {
    const lines = require('fs').readFileSync(0, 'utf8').split('\n');
    const [name, price, stock] = lines[0].split('|');
    const p = new Product(name, Number(price), Number(stock));
    const out = [];
    for (let i = 0; i < parseInt(lines[1]); i++) {
        const [cmd, arg] = lines[2 + i].split(' ');
        if (cmd === 'price') p.price = Number(arg);
        else if (cmd === 'stock') p.stock = Number(arg);
        else if (cmd === 'discount') p.applyDiscount(Number(arg));
        else if (cmd === 'sell') out.push((p.sell(Number(arg)) ? 'Sold ' : 'Cannot sell ') + arg);
        else if (cmd === 'show') out.push(`${p.name}: price ${p.price}, stock ${p.stock}`);
    }
    console.log(out.join('\n'));
})();
