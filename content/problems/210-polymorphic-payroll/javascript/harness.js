(() => {
    const lines = require('fs').readFileSync(0, 'utf8').split('\n');
    const staff = [];
    for (let i = 1; i <= parseInt(lines[0]); i++) {
        const f = lines[i].split('|');
        if (f[0] === 'salaried') staff.push(new SalariedEmployee(f[1], Number(f[2])));
        else if (f[0] === 'hourly') staff.push(new HourlyEmployee(f[1], Number(f[2]), Number(f[3])));
        else if (f[0] === 'commission') staff.push(new CommissionEmployee(f[1], Number(f[2]), Number(f[3]), Number(f[4])));
        else staff.push(new Employee(f[1]));
    }
    const out = [];
    let best = staff[0];
    let total = 0;
    for (const e of staff) {
        out.push(e.describe());
        total += e.pay();
        if (e.pay() > best.pay()) best = e;
    }
    out.push(`Total payroll: ${total}`, `Highest paid: ${best.describe()}`);
    console.log(out.join('\n'));
})();
