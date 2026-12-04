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

int duplicates = 0;
for (int i = 0; i < parcels.Count; i++)
    if (parcels.Take(i).Any(earlier => earlier == parcels[i])) duplicates++;
Console.WriteLine($"Duplicates: {duplicates}");

static int? Fee(Parcel p)
{
    int weight = p.Grams switch
    {
        <= 500 => 60,
        <= 1000 => 90,
        <= 3000 => 150,
        _ => 150 + (p.Grams - 3000 + 999) / 1000 * 50,
    };
    int? zone = p.Zone switch
    {
        "Metro" => 0,
        "Luzon" => 40,
        "Visayas" => 80,
        "Mindanao" => 100,
        _ => null,
    };
    return zone is null ? null : weight + zone + (p is { Fragile: true } ? 30 : 0);
}

record Parcel(string Id, int Grams, string Zone, bool Fragile);
