using static Rollout;

BadChange();
BadCustomer();

static class Rollout
{
    const int CheckoutsPerMinute = 400;
    const int PersonNoticesAfter = 22;
    const int CheckNeedsFailures = 5;
    const int Everyone = 10000;
    const int Cells = 4;
    const int OneCell = Everyone / Cells;
    const int BakeMinutes = 10;
    const int ADay = 1440;
    static readonly int[] Stages = [5, 25, 50, 100];

    const int Servers = 12;
    const int RestartSeconds = 60;
    const int Seconds = 120;
    const ulong Seed = 3007;

    static IEnumerable<ulong> Lcg(ulong seed)
    {
        var x = seed;
        while (true)
        {
            unchecked { x = x * 6364136223846793005UL + 1442695040888963407UL; }
            yield return x >> 33;
        }
    }

    static List<(int Share, int Lasts)> EverywhereAtOnce() => [(Everyone, ADay)];

    static List<(int Share, int Lasts)> InStages(int reach) =>
        Stages.Select(percent => (reach * percent / 100, percent == 100 ? ADay : BakeMinutes)).ToList();

    static List<(int Share, int Lasts)> OneCellADay() =>
        Enumerable.Range(0, Cells).Select(cell => (OneCell * (cell + 1), ADay)).ToList();

    static int ExposedAt(int minute, List<(int Share, int Lasts)> plan)
    {
        foreach (var (share, lasts) in plan)
        {
            if (minute < lasts) return share;
            minute -= lasts;
        }
        return plan[^1].Share;
    }

    static string Percent(int share) =>
        share % 100 == 0 ? $"{share / 100}%" : $"{share / 100}.{share % 100 / 10}%";

    static (int Failed, int Minutes, int Most) RollOut(List<(int Share, int Lasts)> plan, bool checkWorks)
    {
        int failed = 0, most = 0;
        for (var minute = 0; minute < PersonNoticesAfter; minute++)
        {
            var share = ExposedAt(minute, plan);
            most = Math.Max(most, share);
            failed += CheckoutsPerMinute * share / Everyone;
            if (checkWorks && failed >= CheckNeedsFailures) return (failed, minute + 1, most);
        }
        return (failed, PersonNoticesAfter, most);
    }

    public static void BadChange()
    {
        Console.WriteLine($"A change that breaks every checkout it reaches. {CheckoutsPerMinute} checkouts a minute");
        Console.WriteLine("                                           the check catches it      the check misses it; a person"
            + $" notices after {PersonNoticesAfter} min");
        Console.WriteLine("  how the change goes out                  failed   stopped after    failed   most customers it reached");
        (string Label, List<(int Share, int Lasts)> Plan)[] plans =
        [
            ("everywhere at once", EverywhereAtOnce()),
            ("in stages: 5%, 25%, 50%, 100%", InStages(Everyone)),
            ("one cell of four, then wait a day", OneCellADay()),
            ("one cell, in stages inside the cell", InStages(OneCell)),
        ];
        foreach (var (label, plan) in plans)
        {
            var (caught, minutes, _) = RollOut(plan, checkWorks: true);
            var (missed, _, most) = RollOut(plan, checkWorks: false);
            Console.WriteLine($"  {label,-38}{caught,9}   {minutes,4} min    {missed,9}   {Percent(most),8}");
        }
        Console.WriteLine();
    }

    static (int SecondsAllDown, int Untouched) PoisonCustomer(int serversItCanReach)
    {
        using var numbers = Lcg(Seed).GetEnumerator();
        var downUntil = new int[Servers];
        var secondsAllDown = 0;
        for (var second = 0; second < Seconds; second++)
        {
            var up = Enumerable.Range(0, serversItCanReach).Where(s => downUntil[s] <= second).ToList();
            if (up.Count > 0)
            {
                numbers.MoveNext();
                downUntil[up[(int)(numbers.Current % (ulong)up.Count)]] = second + RestartSeconds;
            }
            else
            {
                secondsAllDown++;
            }
        }
        return (secondsAllDown, (Servers - serversItCanReach) * 100 / Servers);
    }

    public static void BadCustomer()
    {
        Console.WriteLine($"One customer whose requests crash the server that handles them. {Servers} servers,"
            + $" a crashed one takes {RestartSeconds} s to come back");
        Console.WriteLine("                                           seconds all its servers were down   customers never affected");
        (string Label, int Reach)[] ways =
        [
            ("one pool: any server takes any customer", Servers),
            ("four cells of three servers", Servers / Cells),
        ];
        foreach (var (label, reach) in ways)
        {
            var (allDown, untouched) = PoisonCustomer(reach);
            Console.WriteLine($"  {label,-38}{allDown,22} of {Seconds}{untouched,24}%");
        }
    }
}
