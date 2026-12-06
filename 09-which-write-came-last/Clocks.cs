using System.Globalization;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

string oldAddress = "12 Alder Street", newAddress = "7 Birch Lane";
var tuesday = new List<Event>
{
    new("load", At(8, 14, 0), "phone", "", ""),
    new("write", At(8, 14, 5), "phone", "app-3", oldAddress),
    new("load", At(8, 14, 20), "laptop", "", ""),
    new("write", At(8, 14, 50), "laptop", "app-1", newAddress),
    new("load", At(8, 15, 50), "laptop", "", ""),
    new("write", At(8, 16, 0), "laptop", "app-1", newAddress),
};
Run("Scenario 1, Tuesday: leo confirms his old address on his phone, then changes it on his laptop",
    ["app-3's clock is 3 min 40 s fast; app-1's is right"],
    [new LastWriteWins(oldAddress, At(7, 0), new() { ["app-1"] = 0, ["app-3"] = 220 }),
     new Lamport(oldAddress, 3, "app-1", new() { ["app-1"] = 3, ["app-3"] = 0 }),
     new VectorClock(oldAddress, new() { ["app-1"] = 3 })],
    tuesday, At(8, 17, 0), "the warehouse prints the label for order 2604",
    v => v == oldAddress ? "  <- his old address" : "");

string flat = "7 Birch Lane, Flat 2, R2T 6M3", postcode = "7 Birch Lane, R2T 6M8", start = "7 Birch Lane, R2T 6M3";
var thursday = new List<Event>
{
    new("load", At(8, 30, 0), "phone", "", ""),
    new("load", At(8, 30, 0), "laptop", "", ""),
    new("write", At(8, 30, 30), "phone", "app-3", flat),
    new("write", At(8, 30, 31), "laptop", "app-1", postcode),
};
Run("Scenario 2, Thursday: clocks fixed; phone and laptop edit the same address, neither seeing the other",
    ["both forms opened at 8:30:00 showing " + start],
    [new LastWriteWins(start, At(8, 20), new() { ["app-1"] = 0, ["app-3"] = 0 }),
     new Lamport(start, 6, "app-1", new() { ["app-1"] = 6, ["app-3"] = 4 }),
     new VectorClock(start, new() { ["app-1"] = 5, ["app-3"] = 1 })],
    thursday, At(8, 31, 0), "leo's address",
    v => v.StartsWith("CONFLICT") ? "" : "  <- one change lost, no error");

static int At(int h, int m, int s = 0) => h * 3600 + m * 60 + s;

static void Run(string title, string[] notes, IMethod[] methods, List<Event> events, int readAt, string reader, Func<string, string> flag)
{
    Console.WriteLine(title);
    foreach (var note in notes) Console.WriteLine($"  {note}");
    foreach (var method in methods)
    {
        Console.WriteLine($"\n  {method.Name}");
        var loaded = new Dictionary<string, object>();
        foreach (var e in events)
        {
            if (e.Kind == "load") { loaded[e.Device] = method.Load(); continue; }
            var (stamp, outcome) = method.Write(e.Server, e.T, e.Value, loaded[e.Device]);
            Console.WriteLine($"    {Fmt.Hms(e.T)}  {e.Device,-7}{e.Server,-7}{e.Value,-31}{stamp,-23}{outcome}");
        }
        Console.WriteLine($"    {Fmt.Hms(readAt)}  {reader}: {method.Read()}{flag(method.Read())}");
    }
    Console.WriteLine();
}

record Event(string Kind, int T, string Device, string Server, string Value);

static class Fmt
{
    public static string Hms(int s) => $"{s / 3600}:{s % 3600 / 60:D2}:{s % 60:D2}";
    public static string Vector(Dictionary<string, int> vc) =>
        "{" + string.Join(", ", vc.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => $"{kv.Key}: {kv.Value}")) + "}";
}

interface IMethod
{
    string Name { get; }
    object Load();
    (string stamp, string outcome) Write(string server, int now, string value, object seen);
    string Read();
}

class LastWriteWins(string value, int stamp, Dictionary<string, int> skew) : IMethod
{
    public string Name => "last write wins (wall clock)";
    public object Load() => stamp;
    public (string, string) Write(string server, int now, string newValue, object seen)
    {
        int mine = now + skew[server];
        if (mine > stamp)
        {
            bool unseen = stamp != (int)seen;
            (value, stamp) = (newValue, mine);
            return ($"stamp {Fmt.Hms(mine)}", unseen ? "kept, replaced a change it never saw" : "kept");
        }
        return ($"stamp {Fmt.Hms(mine)}", $"DROPPED, older than {Fmt.Hms(stamp)}");
    }
    public string Read() => value;
}

class Lamport(string value, int counter, string writer, Dictionary<string, int> local) : IMethod
{
    public string Name => "Lamport clock";
    public object Load() => counter;
    public (string, string) Write(string server, int now, string newValue, object seen)
    {
        local[server] = Math.Max(local[server], (int)seen) + 1;
        int mine = local[server];
        if (mine > counter || (mine == counter && string.CompareOrdinal(server, writer) > 0))
        {
            bool unseen = counter != (int)seen;
            (value, counter, writer) = (newValue, mine, server);
            return ($"counter {mine}", unseen ? "kept, replaced a change it never saw" : "kept");
        }
        if (mine == counter) return ($"counter {mine}", $"DROPPED, a tie with {writer}, which sorts later");
        return ($"counter {mine}", $"DROPPED, lower than {counter}");
    }
    public string Read() => value;
}

class VectorClock(string value, Dictionary<string, int> vc) : IMethod
{
    List<(Dictionary<string, int> vc, string value)> siblings = [(new(vc), value)];
    public string Name => "vector clock";
    public object Load()
    {
        var merged = new Dictionary<string, int>();
        foreach (var (v, _) in siblings)
            foreach (var (k, n) in v) merged[k] = Math.Max(merged.GetValueOrDefault(k), n);
        return merged;
    }
    public (string, string) Write(string server, int now, string newValue, object seen)
    {
        var mine = new Dictionary<string, int>((Dictionary<string, int>)seen);
        mine[server] = mine.GetValueOrDefault(server) + 1;
        siblings = siblings.Where(s => !s.vc.All(kv => kv.Value <= mine.GetValueOrDefault(kv.Key))).ToList();
        siblings.Add((mine, newValue));
        if (siblings.Count > 1)
            return (Fmt.Vector(mine), $"CONFLICT, didn't see {Fmt.Vector(siblings[0].vc)}");
        return (Fmt.Vector(mine), "kept");
    }
    public string Read() => siblings.Count == 1 ? siblings[0].value : "CONFLICT: " + string.Join(" | ", siblings.Select(s => s.value));
}
