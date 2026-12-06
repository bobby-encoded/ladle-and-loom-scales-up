using System.Globalization;
using static Settings;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

Console.WriteLine("Winter Market, midnight: the banner key expires; 2,500 pages a second; 80 connections, 8 cores\n");
Report("1. no protection (the incident)", "no protection");
Report("2. no protection, 400 connections (the first thing we tried)", "no protection, more connections", 400);
Report("3. single-flight", "single-flight");
Report("4. stale-while-revalidate", "stale-while-revalidate");
Report("5. early refresh", "early refresh");

static int PagesAt(int t)
{
    int n = t - Start;
    return PagesPer2Ms * (n + 1) / 2 - PagesPer2Ms * n / 2;
}

static Stats Simulate(string strategy, int connections = 80)
{
    var db = new Database(connections);
    long expires = 0, staleUntil = 0;
    if (strategy == "stale-while-revalidate")
        staleUntil = 5 * 60_000;
    Job? rebuild = null;
    var stats = new Stats();

    for (int t = Start; t < ArrivalsEnd || db.Busy; t++)
    {
        if (t < ArrivalsEnd)
        {
            for (int i = 0; i < PagesAt(t); i++)
            {
                stats.Pages++;
                if (t < expires)
                {
                    if (strategy == "early refresh" && t >= expires - EarlyWindow && rebuild is null)
                    {
                        rebuild = new Job("banner", QueryWork);
                        db.Submit(rebuild);
                    }
                    continue;
                }
                if (t < staleUntil)
                {
                    stats.Stale++;
                    if (rebuild is null)
                    {
                        rebuild = new Job("banner", QueryWork);
                        db.Submit(rebuild);
                    }
                    continue;
                }
                if (strategy.StartsWith("no protection"))
                {
                    var job = new Job("banner", QueryWork);
                    job.Waiting.Add(t);
                    db.Submit(job);
                }
                else if (rebuild is not null)
                    rebuild.Waiting.Add(t);
                else
                {
                    rebuild = new Job("banner", QueryWork);
                    rebuild.Waiting.Add(t);
                    db.Submit(rebuild);
                }
            }
        }

        if (t == CheckoutAt)
        {
            var checkout = new Job("checkout", CheckoutWork);
            checkout.Waiting.Add(t);
            db.Submit(checkout);
        }

        foreach (var job in db.Tick())
        {
            long finished = t + 1;
            stats.BusyUntil = finished;
            foreach (int arrived in job.Waiting)
            {
                if (job.Kind == "checkout") stats.Checkout = finished - arrived;
                else stats.Slowest = Math.Max(stats.Slowest, finished - arrived);
            }
            if (job.Kind == "banner")
            {
                expires = finished + Ttl;
                if (strategy == "stale-while-revalidate") staleUntil = expires + 5 * 60_000;
                if (ReferenceEquals(job, rebuild)) rebuild = null;
            }
        }
    }
    stats.Queries = db.Queries - 1;
    return stats;
}

static void Report(string title, string strategy, int connections = 80)
{
    var s = Simulate(strategy, connections);
    Console.WriteLine(title);
    Console.WriteLine($"  pages rendered             {s.Pages,9:N0}");
    Console.WriteLine($"  banner queries run         {s.Queries,9:N0}");
    Console.WriteLine($"  pages given the old banner {s.Stale,9:N0}");
    Console.WriteLine($"  slowest page waited        {s.Slowest,9:N0} ms");
    Console.WriteLine($"  checkout query took        {s.Checkout,9:N0} ms");
    Console.WriteLine($"  database busy until        {s.BusyUntil,9:N0} ms after midnight\n");
}

class Job(string kind, long work)
{
    public string Kind { get; } = kind;
    public long Work { get; } = work;
    public int Id { get; set; }
    public List<int> Waiting { get; } = [];
}

class Stats
{
    public long Pages, Queries, Stale, Slowest, Checkout, BusyUntil;
}

class Database(int connections)
{
    long served;
    readonly PriorityQueue<Job, (long, int)> running = new();
    readonly Queue<Job> line = new();
    int nextId;
    public long Queries { get; private set; }
    public bool Busy => running.Count > 0 || line.Count > 0;

    public void Submit(Job job)
    {
        job.Id = nextId++;
        Queries++;
        if (running.Count < connections) Begin(job);
        else line.Enqueue(job);
    }

    void Begin(Job job) => running.Enqueue(job, (served + job.Work, job.Id));

    public List<Job> Tick()
    {
        var done = new List<Job>();
        if (running.Count == 0) return done;
        served += Math.Min(1_000, Cores * 1_000 / running.Count);
        while (running.TryPeek(out var job, out var at) && at.Item1 <= served)
        {
            running.Dequeue();
            done.Add(job);
        }
        while (line.Count > 0 && running.Count < connections) Begin(line.Dequeue());
        return done;
    }
}

static class Settings
{
    public const int Start = -1_000, ArrivalsEnd = 10_000;
    public const int PagesPer2Ms = 5;
    public const long QueryWork = 200_000;
    public const long CheckoutWork = 20_000;
    public const int CheckoutAt = 500;
    public const int Cores = 8;
    public const int Ttl = 60_000;
    public const int EarlyWindow = 500;
}
