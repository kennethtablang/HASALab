int n = int.Parse(Console.ReadLine()!);
var parcels = new List<Parcel>();
for (int i = 0; i < n; i++)
{
    string[] f = Console.ReadLine()!.Split('|');
    parcels.Add(new Parcel(f[0], int.Parse(f[1]), f[2], f[3] == "yes"));
}

int total = 0;
foreach (var p in parcels)
{
    int? fee = Fee(p);
    Console.WriteLine(fee is int f ? $"{p.Id}: {f}" : $"{p.Id}: unsupported zone {p.Zone}");
    total += fee ?? 0;
}
Console.WriteLine($"Total: {total}");

// TODO: count parcels equal to an earlier one (records compare by value)
int duplicates = 0;
Console.WriteLine($"Duplicates: {duplicates}");

static int? Fee(Parcel p)
{
    // TODO: use switch expressions with relational patterns (<= 500, ...) and constant patterns ("Metro", ...)
    return null;
}

record Parcel(string Id, int Grams, string Zone, bool Fragile);
