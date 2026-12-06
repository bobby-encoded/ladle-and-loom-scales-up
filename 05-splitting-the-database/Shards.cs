using System.Globalization;
using System.Text;
using static Settings;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

double total = (MillSkus + SmallMakers * SmallSkus) / 60.0;
Console.WriteLine($"Ladle & Loom Market: {total:N0} writes/s in total; one shard handles {Capacity:N0}\n");
Report("1. shard by maker", "maker", 1);
Report("2. shard by maker + product", "maker+sku", Shards);
Report("3. shard by maker, the mill on its own shard", "maker, mill alone", 1);

static uint Fnv1a(string text)
{
    uint h = 0x811C9DC5;
    foreach (byte b in Encoding.UTF8.GetBytes(text)) { h ^= b; unchecked { h *= 0x01000193; } }
    return h;
}

static IEnumerable<(string maker, int skus)> Makers()
{
    yield return (Mill, MillSkus);
    for (int i = 1; i <= SmallMakers; i++) yield return ($"maker-{i:D4}", SmallSkus);
}

static SortedDictionary<string, double> Spread(string strategy)
{
    var load = new Dictionary<string, long>();
    void Add(string shard, long n) => load[shard] = load.GetValueOrDefault(shard) + n;
    foreach (var (maker, skus) in Makers())
    {
        if (strategy == "maker") Add((Fnv1a(maker) % Shards).ToString(), skus);
        else if (strategy == "maker+sku")
            for (int sku = 0; sku < skus; sku++) Add((Fnv1a($"{maker}:{sku}") % Shards).ToString(), 1);
        else Add(maker == Mill ? "mill" : (Fnv1a(maker) % Shards).ToString(), skus);
    }
    return new SortedDictionary<string, double>(load.ToDictionary(kv => kv.Key, kv => kv.Value / 60.0), StringComparer.Ordinal);
}

static void Report(string title, string strategy, int shardsForOneMaker)
{
    var load = Spread(strategy);
    double busiest = load.Values.Max(), average = load.Values.Average();
    Console.WriteLine(title);
    foreach (var (shard, rate) in load)
        Console.WriteLine($"  shard {shard,-5}{rate,9:N0} writes/s{(rate > Capacity ? "   <- over capacity" : "")}");
    Console.WriteLine($"  busiest / average: {busiest / average:F2}   shards for one maker's stock page: {shardsForOneMaker}\n");
}

static class Settings
{
    public const int Shards = 4;
    public const int Capacity = 1_200;
    public const int SmallMakers = 2_999, SmallSkus = 50;
    public const string Mill = "maker-0000";
    public const int MillSkus = 64_000;
}
