using System.Globalization;
using static Settings;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

var titles = new Dictionary<int, string>
{
    [1] = "1. one pool of 40 workers, no timeout",
    [2] = "2. one pool of 40 workers, 1 s timeout",
    [3] = "3. bulkhead (30 pages + 10 checkout), 1 s timeout",
    [4] = "4. bulkhead + 1 s timeout + circuit breaker",
};

Console.WriteLine($"One minute: {PagesPerTick * 10} product pages and {10 / CheckoutEvery} checkout steps a second; " +
                  $"recommendations take {RecsSlow / 10.0:F0} s from {SlowFrom / 10} s to {SlowUntil / 10} s\n");
foreach (int setup in new[] { 1, 2, 3, 4 })
{
    var (stats, recsCalls, noWidget, trips) = Simulate(setup);
    Console.WriteLine(titles[setup]);
    foreach (var (kind, label) in new[] { ("checkout", "checkout"), ("pages", "pages   ") })
    {
        var s = stats[kind];
        Console.WriteLine($"  {label}  done {s.Done,5:N0}   lost {s.Lost,5:N0}   slowest {s.Slowest / 10.0,5:F1} s");
    }
    Console.WriteLine($"  calls to recommendations {recsCalls:N0}   shown without the widget {noWidget:N0}   breaker opened {trips}\n");
}

static int RecsLatency(int tick) => tick >= SlowFrom && tick < SlowUntil ? RecsSlow : RecsFast;

static (Dictionary<string, Stats> stats, int recsCalls, int noWidget, int trips) Simulate(int setup)
{
    bool bulkhead = setup >= 3;
    int? timeout = setup >= 2 ? RecsTimeout : null;
    Breaker? breaker = setup == 4 ? new Breaker() : null;
    var poolNames = bulkhead ? new[] { "pages", "checkout" } : new[] { "shared" };
    var free = bulkhead ? new Dictionary<string, int> { ["pages"] = 30, ["checkout"] = 10 } : new Dictionary<string, int> { ["shared"] = 40 };
    var queues = poolNames.ToDictionary(n => n, _ => new List<(string kind, int arrived)>());
    var running = new List<(int finish, string pool)>();
    var outcomes = new List<(int tick, bool ok)>();
    var stats = new Dictionary<string, Stats> { ["pages"] = new(), ["checkout"] = new() };
    int recsCalls = 0, noWidget = 0, tick = 0;

    while (tick < Seconds * 10 || running.Count > 0 || queues.Values.Any(q => q.Count > 0))
    {
        foreach (var (_, pool) in running.Where(r => r.finish == tick)) free[pool]++;
        running.RemoveAll(r => r.finish == tick);
        if (breaker != null)
        {
            foreach (var (_, ok) in outcomes.Where(o => o.tick == tick)) breaker.Record(ok, tick);
            outcomes.RemoveAll(o => o.tick == tick);
        }

        if (tick < Seconds * 10)
        {
            var pagesQueue = queues[bulkhead ? "pages" : "shared"];
            for (int i = 0; i < PagesPerTick; i++) pagesQueue.Add(("pages", tick));
            if (tick % CheckoutEvery == 0) queues[bulkhead ? "checkout" : "shared"].Add(("checkout", tick));
        }

        foreach (var name in poolNames)
        {
            var queue = queues[name];
            while (queue.Count > 0 && tick - queue[0].arrived >= GiveUp) { stats[queue[0].kind].Lost++; queue.RemoveAt(0); }
            while (queue.Count > 0 && free[name] > 0)
            {
                var (kind, arrived) = queue[0];
                queue.RemoveAt(0);
                free[name]--;
                int work = kind == "pages" ? Render : Payment;
                if (breaker == null || breaker.Allow(tick))
                {
                    recsCalls++;
                    int latency = RecsLatency(tick);
                    int wait = timeout is int t ? Math.Min(latency, t) : latency;
                    outcomes.Add((tick + wait, latency <= wait));
                    work += wait;
                }
                else noWidget++;
                running.Add((tick + work, name));
                stats[kind].Done++;
                stats[kind].Slowest = Math.Max(stats[kind].Slowest, tick + work - arrived);
            }
        }
        tick++;
    }
    return (stats, recsCalls, noWidget, breaker?.Trips ?? 0);
}

class Stats { public int Done, Lost, Slowest; }

class Breaker
{
    string state = "closed";
    int failures, openUntil;
    bool trialOut;
    public int Trips { get; private set; }

    public bool Allow(int tick)
    {
        if (state == "open" && tick >= openUntil) state = "half-open";
        if (state == "closed") return true;
        if (state == "half-open" && !trialOut) { trialOut = true; return true; }
        return false;
    }

    public void Record(bool ok, int tick)
    {
        if (ok) { state = "closed"; failures = 0; trialOut = false; return; }
        failures++;
        if (state == "half-open" || failures >= Settings.TripAfter)
        {
            if (state != "open") Trips++;
            state = "open"; openUntil = tick + Settings.OpenFor; trialOut = false;
        }
    }
}

static class Settings
{
    public const int Seconds = 60;
    public const int PagesPerTick = 6;
    public const int CheckoutEvery = 2;
    public const int Render = 1, Payment = 3;
    public const int RecsFast = 1, RecsSlow = 50;
    public const int SlowFrom = 100, SlowUntil = 400;
    public const int GiveUp = 100;
    public const int RecsTimeout = 10;
    public const int TripAfter = 5, OpenFor = 50;
}
