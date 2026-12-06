using System.Globalization;
using static Settings;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

var rng = new Lcg(3141);
var single = Enumerable.Range(0, 100_000).Select(_ => CallLatency(rng)).ToList();
single.Sort();
double average = single.Average();
Console.WriteLine("One call, as each service's dashboard shows it (100,000 calls):");
Console.WriteLine($"  average {average:F0} ms   p50 {Percentile(single, 500)} ms   p95 {Percentile(single, 950)} ms" +
                  $"   p99 {Percentile(single, 990)} ms   p99.9 {Percentile(single, 999)} ms\n");

Console.WriteLine($"The page waits for its slowest call ({Pages:N0} page loads; slow = over {SlowPageMs} ms):");
Console.WriteLine($"  {"",-22}{"calls",5}{"slow pages",11}{"1-0.99^n",10}{"p50",11}{"p90",11}{"p99",11}");
foreach (int calls in new[] { 1, 10, 40, 100 }) Row("waits for all", calls, hedge: false);
Row("hedged after 50 ms", 40, hedge: true);

static int CallLatency(Lcg rng)
{
    if (rng.Next() % 100 == 0) return (int)(400 + rng.Next() % 601);
    return (int)(10 + rng.Next() % 21);
}

static (int latency, int sent) HedgedLatency(Lcg rng)
{
    int first = CallLatency(rng);
    if (first <= HedgeAfterMs) return (first, 0);
    int second = HedgeAfterMs + CallLatency(rng);
    return (Math.Min(first, second), 1);
}

static int Percentile(List<int> sorted, int perMille)
{
    int rank = (int)(((long)perMille * sorted.Count + 999) / 1000);
    return sorted[rank - 1];
}

static (List<int> times, int slow, int extra) RunPages(int calls, bool hedge)
{
    var rng = new Lcg(2718);
    var times = new List<int>();
    int extra = 0;
    for (int p = 0; p < Pages; p++)
    {
        int slowest = 0;
        for (int c = 0; c < calls; c++)
        {
            int latency;
            if (hedge) { (latency, int sent) = HedgedLatency(rng); extra += sent; }
            else latency = CallLatency(rng);
            slowest = Math.Max(slowest, latency);
        }
        times.Add(slowest);
    }
    times.Sort();
    return (times, times.Count(t => t > SlowPageMs), extra);
}

static void Row(string label, int calls, bool hedge)
{
    var (times, slow, extra) = RunPages(calls, hedge);
    string expected = hedge ? "-" : $"{100 * (1 - Math.Pow(0.99, calls)):F1}%";
    Console.WriteLine($"  {label,-22}{calls,5}{100.0 * slow / Pages,10:F1}%{expected,10}" +
                      $"{Percentile(times, 500),8} ms{Percentile(times, 900),8} ms{Percentile(times, 990),8} ms" +
                      (hedge ? $"   +{100.0 * extra / (Pages * calls):F1}% calls" : ""));
}

class Lcg(uint seed)
{
    uint state = seed;
    public uint Next()
    {
        unchecked { state = state * 1664525u + 1013904223u; }
        return state >> 8;
    }
}

static class Settings
{
    public const int Pages = 10_000;
    public const int SlowPageMs = 300;
    public const int HedgeAfterMs = 50;
}
