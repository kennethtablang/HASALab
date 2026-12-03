(() => {
    const lines = require('fs').readFileSync(0, 'utf8').split('\n');
    const kinds = { note: Notification, email: EmailNotification, sms: SmsNotification, urgent: UrgentSms };
    const items = [];
    for (let i = 1; i <= parseInt(lines[0]); i++) {
        const [kind, to, msg] = lines[i].split('|');
        items.push(new kinds[kind](to, msg));
    }
    const out = [];
    let total = 0;
    for (const item of items) {
        out.push(`${item.send()} (cost ${item.cost()})`);
        total += item.cost();
    }
    out.push(`Total cost: ${total}`);
    console.log(out.join('\n'));
})();
