n = int(input())
nums = list(map(int, input().split()))

largest = nums[0]
for x in nums:
    if x > largest:
        largest = x
print(largest)
