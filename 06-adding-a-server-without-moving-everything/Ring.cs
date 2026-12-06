using System.Globalization;
using System.Text;
using static Settings;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

var keys = new List<string>();
for (int m = 0; m < 2_000; m++)
    for (int p = 0; p < 50; p++) keys.Add($"stock:maker-{m:D4}:{p}");

Console.WriteLine($"Ladle & Loom cache: {keys.Count:N0} keys, adding cache-4 to three servers");
Console.WriteLine($"Before: {Pct(HitRate, 0)} hit rate, {LookupsPerSecond * (1 - HitRate):N0} database reads/s; " +
                  $"the database answers {DbMissCapacity:N0}/s\n");
Report("1. hash mod N", ModN(3), ModN(4));
Report("2. hash ring, 1 point per server", Ring(3, 1), Ring(4, 1));
Report($"3. hash ring, {VirtualNodes} virtual nodes per server", Ring(3, VirtualNodes), Ring(4, VirtualNodes));

static uint Hash32(string text)
{
    uint h = 0x811C9DC5;
    foreach (byte b in Encoding.UTF8.GetBytes(text)) { h ^= b; unchecked { h *= 0x01000193; } }
    unchecked
    {
        h ^= h >> 16;
        h *= 0x85EBCA6B;
        h ^= h >> 13;
        h *= 0xC2B2AE35;
        h ^= h >> 16;
    }
    return h;
}

static string[] Servers(int n) => Enumerable.Range(1, n).Select(i => $"cache-{i}").ToArray();

static Func<string, string> ModN(int n)
{
    var names = Servers(n);
    return key => names[Hash32(key) % (uint)n];
}

static Func<string, string> Ring(int n, int pointsPerServer)
{
    var points = Servers(n)
        .SelectMany(name => Enumerable.Range(0, pointsPerServer).Select(v => (hash: Hash32($"{name}#{v}"), name)))
        .OrderBy(p => p.hash).ThenBy(p => p.name, StringComparer.Ordinal)
        .ToArray();
    var hashes = points.Select(p => p.hash).ToArray();

    return key =>
    {
        int i = LowerBound(hashes, Hash32(key)) % points.Length;
        return points[i].name;
    };
}

static string Pct(double x, int decimals) => (x * 100).ToString("F" + decimals) + "%";

static int LowerBound(uint[] sorted, uint value)
{
    int lo = 0, hi = sorted.Length;
    while (lo < hi)
    {
        int mid = (lo + hi) / 2;
        if (sorted[mid] < value) lo = mid + 1; else hi = mid;
    }
    return lo;
}

void Report(string title, Func<string, string> before, Func<string, string> after)
{
    int moved = 0;
    var movedTo = new SortedSet<string>(StringComparer.Ordinal);
    var perServer = Servers(4).ToDictionary(name => name, _ => 0);
    foreach (var key in keys)
    {
        string oldServer = before(key), newServer = after(key);
        perServer[newServer]++;
        if (oldServer != newServer) { moved++; movedTo.Add(newServer); }
    }
    double stillHit = HitRate * (keys.Count - moved) / keys.Count;
    double dbReads = LookupsPerSecond * (1 - stillHit);
    double average = (double)keys.Count / perServer.Count;
    Console.WriteLine(title);
    Console.WriteLine($"  keys moved: {moved:N0} of {keys.Count:N0} ({Pct((double)moved / keys.Count, 1)})   moved to: " +
                      string.Join(", ", movedTo));
    Console.WriteLine("  keys per server: " + string.Join("  ", perServer.Select(kv => $"{kv.Key} {kv.Value:N0}")));
    Console.WriteLine($"  busiest / average: {perServer.Values.Max() / average:F2}");
    string flag = dbReads > DbMissCapacity ? "   <- over capacity" : "";
    Console.WriteLine($"  hit rate right after: {Pct(stillHit, 0)}   database reads: {dbReads:N0}/s{flag}\n");
}

static class Settings
{
    public const int LookupsPerSecond = 2_000;
    public const double HitRate = 0.95;
    public const int DbMissCapacity = 800;
    public const int VirtualNodes = 160;
}
