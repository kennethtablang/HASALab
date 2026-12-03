public class Calculator
{
    public int Add(int a, int b)
    {
        return a + b;
    }

    public int Add(int a, int b, int c)
    {
        return a + b + c;
    }

    public string Add(string a, string b)
    {
        return a + b;
    }

    public int Add(int[] values)
    {
        int total = 0;
        foreach (int v in values) total += v;
        return total;
    }

    public string Describe(int x)
    {
        return $"integer {x}";
    }

    public string Describe(string s)
    {
        return $"text \"{s}\" ({s.Length} chars)";
    }

    public string Describe(int[] values)
    {
        return $"list of {values.Length} numbers, total {Add(values)}";
    }
}
