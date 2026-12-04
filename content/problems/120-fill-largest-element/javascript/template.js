const lines = require('fs').readFileSync(0, 'utf8').trim().split('\n');
const nums = lines[1].trim().split(/\s+/).map(Number);

let largest = {{blank:1}};
for ({{blank:2}}) {
    if (nums[i] > largest) {
        {{blank:3}}
    }
}
console.log(largest);
