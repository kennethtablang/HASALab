int n = int.Parse(Console.ReadLine()!);
int[] nums = Console.ReadLine()!
    .Split(' ', StringSplitOptions.RemoveEmptyEntries)
    .Select(int.Parse)
    .ToArray();

int largest = nums[0];
for (int i = 1; i < n; i++)
{
    if (nums[i] > largest)
    {
        largest = nums[i];
    }
}
Console.WriteLine(largest);
