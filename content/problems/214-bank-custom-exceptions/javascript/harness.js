(() => {
    const lines = require('fs').readFileSync(0, 'utf8').split('\n');
    const bank = new Bank();
    const out = [];
    for (let i = 1; i <= parseInt(lines[0]); i++) {
        const p = lines[i].split(' ');
        try {
            if (p[0] === 'open') { bank.open(p[1], Number(p[2])); out.push(`Opened ${p[1]} with ${p[2]}`); }
            else if (p[0] === 'deposit') { bank.deposit(p[1], Number(p[2])); out.push(`${p[1]}: ${bank.balance(p[1])}`); }
            else if (p[0] === 'withdraw') { bank.withdraw(p[1], Number(p[2])); out.push(`${p[1]}: ${bank.balance(p[1])}`); }
            else if (p[0] === 'transfer') {
                bank.transfer(p[1], p[2], Number(p[3]));
                out.push(`${p[1]}: ${bank.balance(p[1])}, ${p[2]}: ${bank.balance(p[2])}`);
            } else if (p[0] === 'balance') out.push(`${p[1]}: ${bank.balance(p[1])}`);
        } catch (e) {
            if (e instanceof InsufficientFundsError) out.push(`Error: insufficient funds in ${e.accountId} (short by ${e.shortfall})`);
            else if (e instanceof AccountNotFoundError) out.push(`Error: no account ${e.accountId}`);
            else if (e instanceof InvalidAmountError) out.push(`Error: invalid amount ${e.amount}`);
            else if (e instanceof BankError) out.push(`Error: ${e.message}`);
            else throw e;
        }
    }
    out.push(`Total in bank: ${bank.total()}`);
    console.log(out.join('\n'));
})();
