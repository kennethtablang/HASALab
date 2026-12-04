int n = int.Parse(Console.ReadLine()!);
int[] nums = Console.ReadLine()!
    .Split(' ', StringSplitOptions.RemoveEmptyEntries)
    .Select(int.Parse)
    .ToArray();

int largest = {{blank:1}};
for ({{blank:2}})
{
    if (nums[i] > largest)
    {
        {{blank:3}}
    }
}
Console.WriteLine(largest);
