(() => {
    const lines = require('fs').readFileSync(0, 'utf8').split('\n');
    const [pin, balance] = lines[0].split(' ');
    const vault = new Vault(pin, Number(balance));
    const out = [];
    for (let i = 0; i < parseInt(lines[1]); i++) {
        const p = lines[2 + i].split(' ');
        if (p[0] === 'deposit') out.push(vault.deposit(Number(p[1])) ? 'OK' : 'INVALID');
        else if (p[0] === 'withdraw') out.push(vault.withdraw(p[1], Number(p[2])));
        else if (p[0] === 'balance') { const b = vault.getBalance(p[1]); out.push(b === -1 ? 'DENIED' : b); }
        else if (p[0] === 'locked') out.push(vault.isLocked() ? 'yes' : 'no');
    }
    console.log(out.join('\n'));
})();
