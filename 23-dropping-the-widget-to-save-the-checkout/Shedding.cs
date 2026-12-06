using System.Globalization;
using static Settings;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

int demand = Kinds.Sum(k => k.PerStep * k.Cpu) * 1000 / StepMs;
int available = CpuPerStep * 1000 / StepMs;
Console.WriteLine($"Winter Market preview, 7:00 pm: {Kinds.Sum(k => k.PerStep) * 1000 / StepMs:N0} requests/s for {Seconds} s");
Console.WriteLine($"CPU asked for: {demand:N0} ms/s; CPU available: {available:N0} ms/s ({100 * demand / available}%); customers give up after {GiveUpMs:N0} ms\n");
Report(1, "accept everything");
Report(2, "drop when full");
Report(3, "shed by priority");

static List<int> ArrivalOrder()
{
    int n = Kinds.Length, total = Kinds.Sum(k => k.PerStep);
    var current = new int[n];
    var order = new List<int>();
    for (int a = 0; a < total; a++)
    {
        for (int i = 0; i < n; i++) current[i] += Kinds[i].PerStep;
        int best = 0;
        for (int i = 1; i < n; i++) if (current[i] > current[best]) best = i;
        current[best] -= total;
        order.Add(best);
    }
    return order;
}

static (Stats[] stats, int wastedCpu, int stillWaiting) Simulate(string policy)
{
    int n = Kinds.Length;
    var queues = Enumerable.Range(0, n).Select(_ => new Queue<int>()).ToArray();
    var queuedCpu = new int[n];
    var stats = Enumerable.Range(0, n).Select(_ => new Stats()).ToArray();
    int wastedCpu = 0, budget = 0, limit = MaxWaitMs * CpuPerStep / StepMs;
    var order = ArrivalOrder();

    for (int step = 0; step < Seconds * 1000 / StepMs; step++)
    {
        foreach (int kind in order)
        {
            int cost = Kinds[kind].Cpu;
            stats[kind].Arrived++;
            bool admit;
            if (policy == "accept everything")
                admit = true;
            else if (policy == "drop when full")
                admit = queuedCpu.Sum() + cost <= limit;
            else
                admit = queuedCpu.Take(kind + 1).Sum() + cost <= limit;
            if (admit) { queues[kind].Enqueue(step); queuedCpu[kind] += cost; }
            else stats[kind].Dropped++;
        }

        budget += CpuPerStep;
        while (true)
        {
            int kind = -1;
            if (policy == "shed by priority")
            {
                for (int k = 0; k < n; k++) if (queues[k].Count > 0) { kind = k; break; }
            }
            else
            {
                for (int k = 0; k < n; k++)
                    if (queues[k].Count > 0 && (kind < 0 || queues[k].Peek() < queues[kind].Peek())) kind = k;
            }
            if (kind < 0) { budget = 0; break; }
            int cost = Kinds[kind].Cpu;
            int waitedMs = (step - queues[kind].Peek()) * StepMs;
            if (policy == "shed by priority" && waitedMs >= GiveUpMs)
            {
                queues[kind].Dequeue();
                queuedCpu[kind] -= cost;
                stats[kind].GaveUp++;
                continue;
            }
            if (budget < cost) break;
            queues[kind].Dequeue();
            queuedCpu[kind] -= cost;
            budget -= cost;
            if (waitedMs >= GiveUpMs) { stats[kind].GaveUp++; wastedCpu += cost; }
            else { stats[kind].OnTime++; stats[kind].Waits.Add(waitedMs); }
        }
    }

    return (stats, wastedCpu, queues.Sum(q => q.Count));
}

static void Report(int number, string policy)
{
    var (stats, wastedCpu, stillWaiting) = Simulate(policy);
    Console.WriteLine($"{number}. {policy}");
    Console.WriteLine($"  {"",-14}{"arrived",9}{"on time",10}{"gave up",9}{"dropped",10}   slowest on-time wait");
    for (int i = 0; i < Kinds.Length; i++)
    {
        var s = stats[i];
        double share = 100.0 * s.OnTime / s.Arrived;
        string slowest = s.Waits.Count > 0 ? $"{s.Waits.Max():N0} ms" : "-";
        Console.WriteLine($"  {Kinds[i].Name,-14}{s.Arrived,9:N0}{share,9:F0}%{s.GaveUp,9:N0}{s.Dropped,10:N0}   {slowest}");
    }
    Console.WriteLine($"  CPU spent on customers who had already left: {wastedCpu / 1000.0:N0} s; still queued at the end: {stillWaiting:N0}\n");
}

record Kind(string Name, int PerStep, int Cpu);

class Stats
{
    public int Arrived, OnTime, GaveUp, Dropped;
    public List<int> Waits = new();
}

static class Settings
{
    public const int StepMs = 100;
    public const int Seconds = 60;
    public const int CpuPerStep = 20 * StepMs;
    public const int GiveUpMs = 3_000;
    public const int MaxWaitMs = 500;

    public static readonly Kind[] Kinds =
    [
        new("checkout", 10, 40),
        new("product page", 70, 10),
        new("search", 30, 20),
        new("widget", 90, 10),
    ];
}
