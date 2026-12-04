(() => {
    const lines = require('fs').readFileSync(0, 'utf8').split('\n');
    let pos = 0;
    const products = {}, coupons = {};
    const p = parseInt(lines[pos++]);
    for (let i = 0; i < p; i++) {
        const [code, name, price] = lines[pos++].split('|');
        products[code] = new Product(code, name, Number(price));
    }
    const c = parseInt(lines[pos++]);
    for (let i = 0; i < c; i++) {
        const [code, percent, min] = lines[pos++].split('|');
        coupons[code] = new Coupon(code, Number(percent), Number(min));
    }
    const cart = new Cart();
    const out = [];
    const q = parseInt(lines[pos++]);
    for (let i = 0; i < q; i++) {
        const a = lines[pos++].split(' ');
        if (a[0] === 'add') { cart.add(products[a[1]], Number(a[2])); out.push(`Added ${a[2]} x ${products[a[1]].name}`); }
        else if (a[0] === 'remove') {
            const removed = cart.remove(a[1], Number(a[2]));
            out.push(removed > 0 ? `Removed ${removed} x ${products[a[1]].name}` : `${a[1]} is not in the cart`);
        } else if (a[0] === 'coupon') {
            const coupon = coupons[a[1]];
            out.push(cart.applyCoupon(coupon) ? `Coupon ${coupon.code} applied` : `Coupon ${coupon.code} needs at least ${coupon.minTotal}`);
        } else if (a[0] === 'count') out.push(`Items: ${cart.itemCount()}`);
        else if (a[0] === 'receipt') out.push(cart.receipt());
    }
    console.log(out.join('\n'));
})();
