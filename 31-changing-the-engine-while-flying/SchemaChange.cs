using System.Globalization;
using static Events;

var totals = OrderTotals();
Console.WriteLine($"Ladle & Loom order events: {EventCount} orders. The field {Old} is being renamed to {New}.");
Console.WriteLine($"The producer's deploy rolls out over events {ProducerDeployFrom} to {ProducerDeployTo - 1};"
    + " the three consumers deploy at events"
    + $" {string.Join(", ", ReaderDeployedAt.Select(r => r.At))}\n");
Run("1. rename in one step, and deploy everything \"at the same time\"", RenamedInOneStep, NewReaderStrict, totals);
Run($"2. add the new field, move the readers, remove the old field at event {OldFieldRemovedAt}",
    ExpandThenContract, NewReaderWithFallback, totals);
TheCheck();

static class Events
{
    static readonly long[] PricesCents = [6450, 11900, 2400, 1800, 3200, 24900];
    public const int EventCount = 1000;
    public const int ProducerDeployFrom = 400;
    public const int ProducerDeployTo = 450;
    public static readonly (string Name, int At)[] ReaderDeployedAt = [("email", 430), ("shipping", 470), ("reporting", 520)];
    public const int RebuildAt = 600;
    public const int OldFieldRemovedAt = 800;
    const ulong Seed = 3106;
    public const string Old = "total_cents";
    public const string New = "amount_cents";

    static IEnumerable<ulong> Lcg(ulong seed)
    {
        var x = seed;
        while (true)
        {
            unchecked { x = x * 6364136223846793005UL + 1442695040888963407UL; }
            yield return x >> 33;
        }
    }

    public static List<long> OrderTotals()
    {
        using var numbers = Lcg(Seed).GetEnumerator();
        ulong Next() { numbers.MoveNext(); return numbers.Current; }
        var totals = new List<long>();
        for (var i = 0; i < EventCount; i++)
        {
            var price = PricesCents[Next() % (ulong)PricesCents.Length];
            totals.Add(price * (1 + (long)(Next() % 2)));
        }
        return totals;
    }

    static string Money(long cents) =>
        "$" + (cents / 100).ToString("N0", CultureInfo.InvariantCulture) + "." + (cents % 100).ToString("D2");

    static bool NewProducerWrote(int tick) =>
        tick >= ProducerDeployFrom && (tick >= ProducerDeployTo || tick % 2 == 0);

    public static Dictionary<string, long> RenamedInOneStep(int tick, long total) =>
        new() { ["order_id"] = 7001 + tick, [NewProducerWrote(tick) ? New : Old] = total };

    public static Dictionary<string, long> ExpandThenContract(int tick, long total)
    {
        var e = new Dictionary<string, long> { ["order_id"] = 7001 + tick };
        if (tick < OldFieldRemovedAt) e[Old] = total;
        if (NewProducerWrote(tick)) e[New] = total;
        return e;
    }

    static long? OldReader(Dictionary<string, long> e) => e.TryGetValue(Old, out var v) ? v : null;

    public static long? NewReaderStrict(Dictionary<string, long> e) => e.TryGetValue(New, out var v) ? v : null;

    public static long? NewReaderWithFallback(Dictionary<string, long> e) =>
        e.TryGetValue(New, out var v) ? v : OldReader(e);

    static Dictionary<string, int> Live(List<Dictionary<string, long>> events, Func<Dictionary<string, long>, long?> newReader)
    {
        var unreadable = ReaderDeployedAt.ToDictionary(r => r.Name, _ => 0);
        for (var tick = 0; tick < events.Count; tick++)
            foreach (var (name, deployedAt) in ReaderDeployedAt)
            {
                var reader = tick >= deployedAt ? newReader : OldReader;
                if (reader(events[tick]) is null) unreadable[name]++;
            }
        return unreadable;
    }

    static (int Zeroes, long Missing) Rebuild(List<Dictionary<string, long>> events,
        Func<Dictionary<string, long>, long?> newReader, List<long> totals)
    {
        var zeroes = 0;
        long missing = 0;
        for (var tick = 0; tick < RebuildAt; tick++)
        {
            if (newReader(events[tick]) is not null) continue;
            zeroes++;
            missing += totals[tick];
        }
        return (zeroes, missing);
    }

    public static void Run(string title, Func<int, long, Dictionary<string, long>> shape,
        Func<Dictionary<string, long>, long?> newReader, List<long> totals)
    {
        var events = totals.Select((total, tick) => shape(tick, total)).ToList();
        var unreadable = Live(events, newReader);
        var (zeroes, missing) = Rebuild(events, newReader, totals);
        Console.WriteLine(title);
        Console.WriteLine($"  email: events it could not read (dead-lettered)        {unreadable["email"],4}");
        Console.WriteLine($"  shipping: events it could not read (dead-lettered)     {unreadable["shipping"],4}");
        Console.WriteLine($"  reporting: orders counted as $0.00, no error raised    {unreadable["reporting"],4}");
        Console.WriteLine($"  reporting, rebuilt from the log at event {RebuildAt}: orders counted as $0.00  {zeroes,4}"
            + $"   ({Money(missing)} missing)\n");
    }

    static string Compatibility(HashSet<string> before, HashSet<string> after, Dictionary<string, HashSet<string>> contracts)
    {
        var removed = before.Except(after).OrderBy(f => f, StringComparer.Ordinal).ToList();
        var broken = contracts.Where(c => c.Value.Overlaps(removed)).Select(c => c.Key)
            .OrderBy(n => n, StringComparer.Ordinal).ToList();
        if (broken.Count > 0) return $"BREAKING    removes {string.Join(", ", removed)}, still read by {string.Join(", ", broken)}";
        if (removed.Count > 0) return $"compatible  removes {string.Join(", ", removed)}, which no consumer reads any more";
        return $"compatible  adds {string.Join(", ", after.Except(before).OrderBy(f => f, StringComparer.Ordinal))}";
    }

    public static void TheCheck()
    {
        HashSet<string> v1 = ["order_id", Old];
        HashSet<string> both = ["order_id", Old, New];
        HashSet<string> v2 = ["order_id", New];
        var readingOld = ReaderDeployedAt.ToDictionary(r => r.Name, _ => new HashSet<string> { "order_id", Old });
        var readingNew = ReaderDeployedAt.ToDictionary(r => r.Name, _ => new HashSet<string> { "order_id", New });
        Console.WriteLine("The compatibility check, run in the build before anything is deployed");
        (string Label, HashSet<string> Before, HashSet<string> After, Dictionary<string, HashSet<string>> Contracts)[] steps =
        [
            ("rename in one step", v1, v2, readingOld),
            ($"step 1: add {New}", v1, both, readingOld),
            ($"step 3, too early: remove {Old}", both, v2, readingOld),
            ("step 3, after the readers have moved", both, v2, readingNew),
        ];
        foreach (var (label, before, after, contracts) in steps)
            Console.WriteLine($"  {label,-40}{Compatibility(before, after, contracts)}");
    }
}
