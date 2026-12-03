class Calculator {
    add(...args) {
        if (args.length === 1 && Array.isArray(args[0])) return args[0].reduce((a, b) => a + b, 0);
        if (typeof args[0] === 'string') return args.join('');
        return args.reduce((a, b) => a + b, 0);
    }

    describe(value) {
        if (Array.isArray(value)) return `list of ${value.length} numbers, total ${this.add(value)}`;
        if (typeof value === 'string') return `text "${value}" (${value.length} chars)`;
        return `integer ${value}`;
    }
}
