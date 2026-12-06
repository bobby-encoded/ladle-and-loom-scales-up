using System.Globalization;
using static Settings;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

Console.WriteLine("A burst at the window edge: 10 requests from one account between 9,900 and 10,080 ms");
Console.WriteLine($"  let through: fixed window {EdgeBurst(new FixedWindow())}, sliding window {EdgeBurst(new SlidingWindow())}, " +
                  $"token bucket {EdgeBurst(new TokenBucket())}\n");
Console.WriteLine("Winter Market, 12:11 am: 200 linen throws; a bot on 20 accounts (400 requests/s) and 1,000 people\n");
Report("1. no limits (the incident)", new NoLimit());
Report("2. fixed window: 5 per 10-second window, per account", new FixedWindow());
Report("3. sliding window: 5 in any 10 seconds, per account", new SlidingWindow());
Report("4. token bucket: burst 2, then 1 every 2 s, per account", new TokenBucket());
Report("5. token bucket + one throw per customer (the fix)", new TokenBucket(), onePerCustomer: true);

static (PriorityQueue<Request, (int, int)> events, int seq) MakeTraffic()
{
    var rng = new Lcg(2_718);
    var events = new PriorityQueue<Request, (int, int)>();
    int seq = 0;
    void Add(int t, string who, string kind, int attempt) { events.Enqueue(new Request(t, who, kind, attempt), (t, seq)); seq++; }
    for (int b = 0; b < BotAccounts; b++)
        for (int t = b * 2; t < Duration; t += BotEvery) Add(t, $"bot-{b:D2}", "bot", 1);
    for (int p = 0; p < People; p++)
    {
        int t = (int)rng.Next(Duration);
        Add(t, $"person-{p:D4}", "person", 1);
        if (rng.Next(100) < DoubleClickPct) Add(t + 200, $"person-{p:D4}", "person", 1);
    }
    return (events, seq);
}

static int MostInOneSecond(List<int> times)
{
    int best = 0, left = 0;
    for (int right = 0; right < times.Count; right++)
    {
        while (times[right] - times[left] >= 1_000) left++;
        best = Math.Max(best, right - left + 1);
    }
    return best;
}

static Dictionary<string, int?> Simulate(ILimiter limiter, bool onePerCustomer)
{
    var (events, seq) = MakeTraffic();
    int stock = Stock;
    var bought = new Dictionary<string, int>();
    var stats = new Dictionary<string, int?> { ["bot"] = 0, ["person"] = 0, ["refused"] = 0, ["sold_out"] = null };
    var letThrough = new Dictionary<string, List<int>>();
    while (events.Count > 0)
    {
        var r = events.Dequeue();
        if (!limiter.Allow(r.Who, r.T))
        {
            if (r.Kind == "person")
            {
                stats["refused"]++;
                if (r.Attempt < Tries) { events.Enqueue(r with { T = r.T + RetryAfter, Attempt = r.Attempt + 1 }, (r.T + RetryAfter, seq)); seq++; }
            }
            continue;
        }
        if (!letThrough.TryGetValue(r.Who, out var list)) letThrough[r.Who] = list = [];
        list.Add(r.T);
        if (stock == 0) continue;
        if (r.Kind == "person" && bought.GetValueOrDefault(r.Who) > 0) continue;
        if (onePerCustomer && bought.GetValueOrDefault(r.Who) > 0) continue;
        stock--;
        bought[r.Who] = bought.GetValueOrDefault(r.Who) + 1;
        stats[r.Kind]++;
        if (stock == 0) stats["sold_out"] = r.T;
    }
    stats["burst"] = letThrough.Where(kv => kv.Key.StartsWith("bot")).Max(kv => MostInOneSecond(kv.Value));
    return stats;
}

static int EdgeBurst(ILimiter limiter)
{
    int n = 0;
    for (int t = 9_900; t < 10_100; t += 20) if (limiter.Allow("edge", t)) n++;
    return n;
}

static void Report(string title, ILimiter limiter, bool onePerCustomer = false)
{
    var s = Simulate(limiter, onePerCustomer);
    string soldOut = s["sold_out"] is int at ? $"{at,7:N0} ms" : "    not sold out";
    Console.WriteLine(title);
    Console.WriteLine($"  {$"throws to the bot ({BotAccounts} accounts)",-40}{s["bot"],7:N0}");
    Console.WriteLine($"  throws to people                        {s["person"],7:N0}");
    Console.WriteLine($"  people's requests refused by the limit  {s["refused"],7:N0}");
    Console.WriteLine($"  most one bot account got through in 1 s {s["burst"],7:N0}");
    Console.WriteLine($"  sold out after                       {soldOut}\n");
}

record Request(int T, string Who, string Kind, int Attempt);

interface ILimiter { bool Allow(string key, int t); }

class NoLimit : ILimiter
{
    public bool Allow(string key, int t) => true;
}

class FixedWindow : ILimiter
{
    readonly Dictionary<(string, int), int> counts = [];
    public bool Allow(string key, int t)
    {
        var k = (key, t / Window);
        counts[k] = counts.GetValueOrDefault(k) + 1;
        return counts[k] <= Limit;
    }
}

class SlidingWindow : ILimiter
{
    readonly Dictionary<string, Queue<int>> log = [];
    public bool Allow(string key, int t)
    {
        if (!log.TryGetValue(key, out var q)) log[key] = q = new Queue<int>();
        while (q.Count > 0 && q.Peek() <= t - Window) q.Dequeue();
        if (q.Count < Limit) { q.Enqueue(t); return true; }
        return false;
    }
}

class TokenBucket : ILimiter
{
    readonly Dictionary<string, (int units, int last)> buckets = [];
    public bool Allow(string key, int t)
    {
        var (units, last) = buckets.TryGetValue(key, out var b) ? b : (Burst * RefillMs, t);
        units = Math.Min(Burst * RefillMs, units + (t - last));
        if (units >= RefillMs)
        {
            buckets[key] = (units - RefillMs, t);
            return true;
        }
        buckets[key] = (units, t);
        return false;
    }
}

class Lcg(ulong state)
{
    public ulong Next(int n)
    {
        unchecked { state = state * 6364136223846793005UL + 1442695040888963407UL; }
        return (state >> 33) % (ulong)n;
    }
}

static class Settings
{
    public const int Stock = 200;
    public const int Duration = 120_000;
    public const int BotAccounts = 20, BotEvery = 50;
    public const int People = 1_000, DoubleClickPct = 30;
    public const int RetryAfter = 3_000, Tries = 3;
    public const int Limit = 5, Window = 10_000;
    public const int Burst = 2, RefillMs = 2_000;
}
