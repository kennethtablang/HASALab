(() => {
    const lines = require('fs').readFileSync(0, 'utf8').split('\n');
    const tickets = [];
    const out = [];
    for (let i = 1; i <= parseInt(lines[0]); i++) {
        const space = lines[i].indexOf(' ');
        const word = space < 0 ? lines[i] : lines[i].slice(0, space);
        const rest = space < 0 ? '' : lines[i].slice(space + 1);
        if (word === 'new') {
            const t = new Ticket(rest);
            tickets.push(t);
            out.push(`Ticket #${t.number} issued to ${rest}`);
        } else if (word === 'count') out.push(`Issued: ${Ticket.issuedCount()}`);
        else if (word === 'reset') { Ticket.resetCounter(); out.push('Counter reset'); }
        else if (word === 'info') {
            const t = tickets[parseInt(rest) - 1];
            out.push(`Ticket #${t.number} belongs to ${t.holder}`);
        }
    }
    console.log(out.join('\n'));
})();
