using System.Globalization;
using static Settings;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

Part1();
Part2();

static List<string> Nearest(Dictionary<string, int> latency) =>
    latency.OrderBy(kv => kv.Value).ThenBy(kv => Array.IndexOf(Copies, kv.Key)).Select(kv => kv.Key).ToList();

static IEnumerable<List<string>> Combinations(int k, int start = 0)
{
    if (k == 0) { yield return new List<string>(); yield break; }
    for (int i = start; i <= Copies.Length - k; i++)
        foreach (var rest in Combinations(k - 1, i + 1))
            yield return new List<string> { Copies[i] }.Concat(rest).ToList();
}

static (int stale, int total) StaleReads(int w, int r)
{
    int stale = 0, total = 0;
    foreach (var written in Combinations(w))
        foreach (var asked in Combinations(r))
        {
            total++;
            if (!written.Intersect(asked).Any()) stale++;
        }
    return (stale, total);
}

static void Part1()
{
    Console.WriteLine($"Part 1: N = {N} copies. Which mixes of W and R can miss the latest write?\n");
    Console.WriteLine($"{"W",-3}{"R",-3}{"R+W>N",-7}{"stale reads (worst case)",-26}{"read in EU",-12}{"write in NA",-13}one copy down");
    foreach (var (w, r) in new[] { (1, 1), (1, 2), (2, 1), (2, 2), (1, 3), (3, 1) })
    {
        var (stale, total) = StaleReads(w, r);
        int readMs = FromEu[Nearest(FromEu)[r - 1]];
        int writeMs = FromNa[Nearest(FromNa)[w - 1]];
        string down = $"reads {(r < N ? "ok" : "FAIL")}, writes {(w < N ? "ok" : "FAIL")}";
        Console.WriteLine($"{w,-3}{r,-3}{(r + w > N ? "yes" : "no"),-7}{$"{stale} of {total}",-26}{$"{readMs} ms",-12}{$"{writeMs} ms",-13}{down}");
    }
}

static string Write(Dictionary<string, (int version, int price)> copies, int w, int version, int price, HashSet<string> reachable)
{
    var stored = Nearest(FromNa).Where(reachable.Contains).ToList();
    foreach (var c in stored) copies[c] = (version, price);
    return stored.Count < w ? $"FAILED, {stored.Count} of {w} copies answered" : "ok";
}

static (int price, List<string> asked, List<string> repaired) Read(Dictionary<string, (int version, int price)> copies, int r)
{
    var asked = Nearest(FromEu).Take(r).ToList();
    var (version, price) = asked.Select(c => copies[c]).Max();
    var repaired = asked.Where(c => copies[c].version < version).ToList();
    foreach (var c in repaired) copies[c] = (version, price);
    return (price, asked, repaired);
}

static void Part2()
{
    Console.WriteLine("\nPart 2: the night of the incident");
    Console.WriteLine("  the duvet is $199 (version 1) on every copy; at midnight it goes back to $249 (version 2)");
    Console.WriteLine("  the link to Europe is down from 11:50 pm to 4:10 am: eu-1 misses the write and never gets it\n");
    var settings = new (int w, int r, string label)[]
    {
        (1, 1, "what we ran"),
        (3, 1, "the first thing we tried"),
        (2, 1, "W=2 alone"),
        (2, 2, "the fix"),
    };
    foreach (var (w, r, label) in settings)
    {
        var copies = Copies.ToDictionary(c => c, _ => (version: 1, price: 199));
        string result = Write(copies, w, 2, 249, new HashSet<string> { "na-1", "na-2" });
        var (price, asked, repaired) = Read(copies, r);
        string verdict = price == 199 ? "  <- yesterday's price" : "";
        Console.WriteLine($"  W={w} R={r}  ({label})");
        Console.WriteLine($"    midnight write: {result}");
        Console.WriteLine($"    9:12 am read in Europe: ${price} from {string.Join(", ", asked)}{verdict}");
        if (repaired.Count > 0) Console.WriteLine($"    read repair: {string.Join(", ", repaired)} updated to version 2");
    }
}

static class Settings
{
    public static readonly string[] Copies = { "na-1", "na-2", "eu-1" };
    public static readonly int N = Copies.Length;
    public static readonly Dictionary<string, int> FromNa = new() { ["na-1"] = 1, ["na-2"] = 2, ["eu-1"] = 90 };
    public static readonly Dictionary<string, int> FromEu = new() { ["eu-1"] = 2, ["na-1"] = 90, ["na-2"] = 91 };
}
