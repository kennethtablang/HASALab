(() => {
    const lines = require('fs').readFileSync(0, 'utf8').split('\n');
    const current = parseInt(lines[0]);
    const n = parseInt(lines[1]);
    const out = [];
    for (let i = 0; i < n; i++) {
        const [title, author, year] = lines[2 + i].split('|');
        const book = new Book(title, author, parseInt(year));
        out.push(book.describe() + (book.isClassic(current) ? ' [classic]' : ''));
    }
    console.log(out.join('\n'));
})();
