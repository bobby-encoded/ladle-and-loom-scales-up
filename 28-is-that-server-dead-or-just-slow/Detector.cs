using static Watch;

Detectors();
Cascade();

static class Watch
{
    const int HeartbeatMs = 1000;
    const int JitterMs = 100;
    const ulong PauseOneIn = 50;
    const int PauseMinMs = 1500;
    const ulong PauseSpreadMs = 3001;
    const int Heartbeats = 3600;
    const int Window = 200;
    const int TightMs = 2000;
    const int LooseMs = 10000;
    const ulong Seed = 2804;

    const int Servers = 5;
    const int ServerCanServe = 110;
    const int Offered = 420;
    const int CheckPassesBelow = 90;
    const int PausedServer = 2;
    const int PauseFrom = 10;
    const int PauseTo = 15;
    const int Seconds = 60;
    const int MissesToRemove = 2;
    const int PassesToReturn = 2;
    const int IgnoreChecksBelowHealthy = 50;

    static IEnumerable<ulong> Lcg(ulong seed)
    {
        var x = seed;
        while (true)
        {
            unchecked { x = x * 6364136223846793005UL + 1442695040888963407UL; }
            yield return x >> 33;
        }
    }

    static List<int> HeartbeatGaps(bool pauses)
    {
        using var numbers = Lcg(Seed).GetEnumerator();
        ulong Next() { numbers.MoveNext(); return numbers.Current; }
        var gaps = new List<int>();
        for (var i = 0; i < Heartbeats; i++)
        {
            ulong jitter = Next(), roll = Next(), length = Next();
            var gap = HeartbeatMs - JitterMs + (int)(jitter % (2 * JitterMs + 1));
            if (pauses && roll % PauseOneIn == 0) gap += PauseMinMs + (int)(length % PauseSpreadMs);
            gaps.Add(gap);
        }
        return gaps;
    }

    static Func<List<int>, int> Fixed(int timeoutMs) => _ => timeoutMs;

    static int Adaptive(List<int> recent) => recent.Max() * 6 / 5;

    static (int FalseAlarms, int Notices) Watching(List<int> gaps, Func<List<int>, int> timeoutFor)
    {
        var falseAlarms = 0;
        for (var i = Window; i < gaps.Count; i++)
            if (gaps[i] > timeoutFor(gaps.GetRange(i - Window, Window))) falseAlarms++;
        return (falseAlarms, timeoutFor(gaps.GetRange(gaps.Count - Window, Window)));
    }

    public static void Detectors()
    {
        var calm = HeartbeatGaps(pauses: false);
        var pausing = HeartbeatGaps(pauses: true);
        var longGaps = pausing.Count(gap => gap > TightMs);
        Console.WriteLine($"One hour of heartbeats, one a second. The second server pauses now and then ({longGaps} gaps over 2 s)."
            + " Neither one crashes until the end\n");
        Console.WriteLine("                                          a calm server            a server that pauses");
        Console.WriteLine("  detector                             false alarms  notices     false alarms  notices");
        (string Label, Func<List<int>, int> TimeoutFor)[] ways =
        [
            ("fixed timeout, 2 s", Fixed(TightMs)),
            ("fixed timeout, 10 s", Fixed(LooseMs)),
            ("adaptive: longest recent gap + 20%", Adaptive),
        ];
        foreach (var (label, timeoutFor) in ways)
        {
            var (calmAlarms, calmNotice) = Watching(calm, timeoutFor);
            var (pauseAlarms, pauseNotice) = Watching(pausing, timeoutFor);
            Console.WriteLine($"  {label,-36}{calmAlarms,12}  {calmNotice,5} ms {pauseAlarms,14}  {pauseNotice,5} ms");
        }
        Console.WriteLine();
    }

    static bool IsPaused(int server, int second) => server == PausedServer && second >= PauseFrom && second < PauseTo;

    static bool HealthCheckPasses(int server, int second, int load) =>
        !IsPaused(server, second) && load * 100 < CheckPassesBelow * ServerCanServe;

    static List<int> WhoGetsTraffic(bool[] healthy, bool failOpen)
    {
        var marked = Enumerable.Range(0, Servers).Where(s => healthy[s]).ToList();
        if (failOpen && marked.Count * 100 < IgnoreChecksBelowHealthy * Servers) return Enumerable.Range(0, Servers).ToList();
        return marked;
    }

    static (int Failed, int MarkedDead, int SecondsWithNobody) OneMinute(bool failOpen)
    {
        var healthy = Enumerable.Repeat(true, Servers).ToArray();
        var misses = new int[Servers];
        var passes = new int[Servers];
        int failed = 0, secondsWithNobody = 0, markedDead = 0;
        for (var second = 0; second < Seconds; second++)
        {
            var serving = WhoGetsTraffic(healthy, failOpen);
            if (serving.Count == 0)
            {
                failed += Offered;
                secondsWithNobody++;
            }
            var share = serving.Count > 0 ? Offered / serving.Count : 0;
            foreach (var s in serving)
                failed += IsPaused(s, second) ? share : Math.Max(0, share - ServerCanServe);
            for (var s = 0; s < Servers; s++)
            {
                if (HealthCheckPasses(s, second, serving.Contains(s) ? share : 0))
                {
                    passes[s]++;
                    misses[s] = 0;
                }
                else
                {
                    misses[s]++;
                    passes[s] = 0;
                }
                if (healthy[s] && misses[s] >= MissesToRemove)
                {
                    healthy[s] = false;
                    markedDead++;
                }
                else if (!healthy[s] && passes[s] >= PassesToReturn)
                {
                    healthy[s] = true;
                }
            }
        }
        return (failed, markedDead, secondsWithNobody);
    }

    public static void Cascade()
    {
        Console.WriteLine($"{Servers} storefront servers, {Offered} requests a second, each server can take {ServerCanServe}."
            + $" One server pauses for {PauseTo - PauseFrom} s. Nothing crashes");
        Console.WriteLine("                                                    requests failed  marked dead  seconds with no server");
        (string Label, bool FailOpen)[] ways =
        [
            ("send traffic only to servers that pass", false),
            ("under half passing: ignore the checks", true),
        ];
        foreach (var (label, failOpen) in ways)
        {
            var (failed, markedDead, nobody) = OneMinute(failOpen);
            Console.WriteLine($"  {label,-48}{failed,17}{markedDead,13}{nobody,24}");
        }
        var alone = Offered / Servers * (PauseTo - PauseFrom);
        Console.WriteLine($"  {"the pause by itself, with no health checks",-48}{alone,17}{0,13}{0,24}");
    }
}
