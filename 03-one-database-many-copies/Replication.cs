using static Settings;

Console.WriteLine($"Ladle & Loom, Wednesday 2:14 pm: the database dies after {OrdersToday} orders today\n");
Console.WriteLine($"{"recovery",-34}{"orders lost",12}{"back in",12}{"extra wait per write",24}");
Console.WriteLine($"{"A. restore last night backup",-34}{OrdersToday,12}{$"{RestoreMinutes} min",12}{"0 ms",24}");
var (lost, _) = Run("async");
Console.WriteLine($"{"B. promote an async follower",-34}{lost,12}{$"{PromoteSeconds} s",12}{"0 ms",24}");
(lost, var waited) = Run("sync");
Console.WriteLine($"{"C. promote a sync follower",-34}{lost,12}{$"{PromoteSeconds} s",12}{$"{waited / OrdersToday} ms",24}");

static (int lost, int waitedMs) Run(string mode)
{
    var follower = new Follower();
    var leader = new Leader(mode, follower);
    for (int orderId = 1; orderId <= OrdersToday; orderId++) leader.Write(orderId);
    return (OrdersToday - follower.Log.Count, leader.WaitedMs);
}

class Follower
{
    public List<int> Log = [];
    public void Apply(IEnumerable<int> entries) => Log.AddRange(entries);
}

class Leader(string mode, Follower follower)
{
    readonly List<int> log = [];
    List<int> unsent = [];
    public int WaitedMs;

    public void Write(int orderId)
    {
        log.Add(orderId);
        if (mode == "sync")
        {
            follower.Apply([orderId]);
            WaitedMs += RoundTripMs;
        }
        else
        {
            unsent.Add(orderId);
            if (unsent.Count == ShipEvery)
            {
                follower.Apply(unsent);
                unsent = [];
            }
        }
    }
}

static class Settings
{
    public const int OrdersToday = 40;
    public const int ShipEvery = 6;
    public const int RoundTripMs = 2;
    public const int RestoreMinutes = 45;
    public const int PromoteSeconds = 30;
}
