(() => {
    const lines = require('fs').readFileSync(0, 'utf8').split('\n');
    const people = [];
    const out = [];
    for (let i = 1; i <= parseInt(lines[0]); i++) {
        const sp = lines[i].indexOf(' ');
        const kind = sp < 0 ? lines[i] : lines[i].slice(0, sp);
        const f = sp < 0 ? [] : lines[i].slice(sp + 1).split('|');
        if (kind === 'person') {
            const p = new Person(f[0], Number(f[1]));
            people.push(p);
            out.push(p.introduce());
        } else if (kind === 'student') {
            const s = new Student(f[0], Number(f[1]), f[2], Number(f[3]));
            people.push(s);
            out.push(s.introduce(), s.study());
        } else if (kind === 'teacher') {
            const t = new Teacher(f[0], Number(f[1]), f[2]);
            people.push(t);
            out.push(t.introduce(), t.teach());
        } else if (kind === 'promote') {
            const s = people[Number(f[0]) - 1];
            out.push(s.promote() ? `${s.name} is now in year ${s.yearLevel}` : `${s.name} is ready to graduate`);
        } else if (kind === 'birthday') {
            people.forEach(p => p.birthday());
            out.push('Ages: ' + people.map(p => `${p.name} ${p.age}`).join(', '));
        }
    }
    console.log(out.join('\n'));
})();
