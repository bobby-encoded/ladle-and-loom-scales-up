using System.Globalization;
using static Settings;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

Console.WriteLine($"{Ticks * NewPerTick:N0} payments in one minute; the provider takes {Capacity * 10}/s and falls over above {FallsOverAbove * 10}/s");
Console.WriteLine("Each character is one second:  . fine   # some calls turned away   ~ frozen   X down\n");
foreach (int seconds in new[] { 3, 10 })
{
    Console.WriteLine($"=== the provider freezes for {seconds} seconds ===\n");
    int freezeEnd = FreezeStart + seconds * 10;
    Report("1. retry right away, at two layers (up to 16 calls a payment)", "now", 16, freezeEnd);
    Report("2. exponential backoff, no jitter (2 s, 4 s, 8 s)", "backoff", 4, freezeEnd);
    Report("3. exponential backoff + full jitter", "jitter", 4, freezeEnd);
    Report("4. backoff + jitter + retry budget (about 1 retry per 10 calls)", "budget", 4, freezeEnd);
}

static (int calls, int peak, int crashes, int paid, int notPaid, string marks) Simulate(string strategy, int maxAttempts, int freezeEnd)
{
    var rng = new Lcg(2718);
    var due = new Dictionary<int, List<(int payment, int attempt)>>();
    var hung = new List<(int payment, int attempt)>();
    int downUntil = -1, tokens = BudgetMax;
    int paid = 0, givenUp = 0, calls = 0, crashes = 0, nextPayment = 0;
    var perSecond = new int[Ticks / 10];
    var marks = Enumerable.Repeat('.', Ticks / 10).ToArray();

    void Failed(int payment, int attempt, int tick)
    {
        if (attempt + 1 >= maxAttempts) { givenUp++; return; }
        if (strategy == "budget")
        {
            if (tokens < RetryCost) { givenUp++; return; }
            tokens -= RetryCost;
        }
        int wait;
        if (strategy == "now") wait = 1;
        else if (strategy == "backoff") wait = BaseTicks * (1 << attempt);
        else wait = 1 + rng.Below(BaseTicks * (1 << attempt));
        if (!due.TryGetValue(tick + wait, out var list)) due[tick + wait] = list = new();
        list.Add((payment, attempt + 1));
    }

    for (int tick = 0; tick < Ticks; tick++)
    {
        var callsNow = new List<(int payment, int attempt)>();
        for (int i = 0; i < NewPerTick; i++) callsNow.Add((nextPayment++, 0));
        if (due.Remove(tick, out var retries)) callsNow.AddRange(retries);
        calls += callsNow.Count;
        perSecond[tick / 10] += callsNow.Count;

        if (tick >= FreezeStart && tick < freezeEnd) { hung.AddRange(callsNow); marks[tick / 10] = '~'; continue; }
        if (tick == freezeEnd)
        {
            foreach (var (payment, attempt) in hung) Failed(payment, attempt, tick);
            hung.Clear();
        }
        if (tick <= downUntil || callsNow.Count > FallsOverAbove)
        {
            if (tick > downUntil) { crashes++; downUntil = tick + RestartTicks; }
            foreach (var (payment, attempt) in callsNow) Failed(payment, attempt, tick);
            marks[tick / 10] = 'X';
            continue;
        }
        for (int i = 0; i < callsNow.Count; i++)
        {
            var (payment, attempt) = callsNow[i];
            if (i < Capacity)
            {
                paid++;
                if (attempt == 0) tokens = Math.Min(BudgetMax, tokens + BudgetEarn);
            }
            else
            {
                Failed(payment, attempt, tick);
                if (marks[tick / 10] == '.') marks[tick / 10] = '#';
            }
        }
    }

    int stillWaiting = due.Values.Sum(l => l.Count);
    return (calls, perSecond.Max(), crashes, paid, givenUp + stillWaiting, new string(marks));
}

static void Report(string title, string strategy, int maxAttempts, int freezeEnd)
{
    var (calls, peak, crashes, paid, notPaid, marks) = Simulate(strategy, maxAttempts, freezeEnd);
    Console.WriteLine(title);
    Console.WriteLine($"  {marks}");
    Console.WriteLine($"  calls {calls:N0}   busiest second {peak:N0}   crashes {crashes}   paid {paid:N0}   not paid {notPaid:N0}\n");
}

class Lcg(uint seed)
{
    uint state = seed;
    public int Below(int n)
    {
        unchecked { state = state * 1664525u + 1013904223u; }
        return (int)((state >> 8) % (uint)n);
    }
}

static class Settings
{
    public const int Ticks = 600;
    public const int NewPerTick = 4;
    public const int Capacity = 10;
    public const int FallsOverAbove = 20;
    public const int RestartTicks = 20;
    public const int FreezeStart = 50;
    public const int BaseTicks = 20;
    public const int BudgetEarn = 1, BudgetMax = 500, RetryCost = 10;
}
