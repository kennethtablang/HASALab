const lines = require('fs').readFileSync(0, 'utf8').trim().split('\n');
const nums = lines[1].trim().split(/\s+/).map(Number);

let largest = nums[0];
for (let i = 1; i < nums.length; i++) {
    if (nums[i] > largest) {
        largest = nums[i];
    }
}
console.log(largest);
