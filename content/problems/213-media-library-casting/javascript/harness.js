(() => {
    const lines = require('fs').readFileSync(0, 'utf8').split('\n');
    const n = parseInt(lines[0]);
    const items = [];
    for (let i = 1; i <= n; i++) {
        const f = lines[i].split('|');
        if (f[0] === 'book') items.push(new Book(f[1], Number(f[2])));
        else if (f[0] === 'movie') items.push(new Movie(f[1], Number(f[2])));
        else if (f[0] === 'song') items.push(new Song(f[1], Number(f[2]), f[3]));
        else items.push(new MediaItem(f[1]));
    }
    const out = [];
    const q = parseInt(lines[n + 1]);
    for (let i = 0; i < q; i++) {
        const line = lines[n + 2 + i];
        const sp = line.indexOf(' ');
        const word = sp < 0 ? line : line.slice(0, sp);
        const rest = sp < 0 ? '' : line.slice(sp + 1);
        if (word === 'describe') out.push(Library.describe(items[Number(rest) - 1]));
        else if (word === 'pages') {
            const pages = Library.pagesOf(items[Number(rest) - 1]);
            out.push(pages === -1 ? 'not a book' : pages);
        } else if (word === 'totals') {
            const s = Library.totalPlaySeconds(items);
            out.push(`Pages: ${Library.totalPages(items)} | Play time: ${Math.floor(s / 60)} min ${s % 60} s`);
        } else if (word === 'artist') out.push(`${Library.countByArtist(items, rest)} song(s) by ${rest}`);
    }
    console.log(out.join('\n'));
})();
