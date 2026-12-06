using System.Globalization;
using static Settings;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

Console.WriteLine("Ladle & Loom: who is the primary database?\n");
WatchdogRun();
RaftRun();
Sizes();

static string Ms(int t) => $"t={t * TickMs,5:N0} ms";

static void WatchdogRun()
{
    Console.WriteLine("A. Two database servers and a watchdog (what we had)");
    int splitAt = 100, healAt = 400, end = 450;
    var primaries = new List<string> { "db-1" };
    var stock = new Dictionary<string, int> { ["db-1"] = Stock, ["db-2"] = Stock };
    var confirmed = new Dictionary<string, int> { ["db-1"] = 0, ["db-2"] = 0 };
    int soldOut = 0, failed = 0, missed = 0;
    Console.WriteLine($"  {Ms(0)}  db-1 is primary; db-2 copies it; a watchdog on db-2 checks db-1 every 100 ms");
    for (int t = 0; t < end; t++)
    {
        bool split = splitAt <= t && t < healAt;
        if (t == splitAt) Console.WriteLine($"  {Ms(t)}  network split: zone 1 and zone 2 can't reach each other");
        if (t == healAt) Console.WriteLine($"  {Ms(t)}  network healed");
        if (t % 10 == 0 && !primaries.Contains("db-2"))
        {
            missed = split ? missed + 1 : 0;
            if (missed == 3)
            {
                primaries.Add("db-2");
                Console.WriteLine($"  {Ms(t)}  db-2's watchdog: 3 checks missed -> promotes db-2, points the primary name at it");
            }
        }
        if (t % OrderEvery == 10)
        {
            foreach (int zone in new[] { 1, 2 })
            {
                string target;
                if (zone == 1 || !split) target = "db-1";
                else if (primaries.Contains("db-2")) target = "db-2";
                else { failed++; continue; }
                if (stock[target] == 0) { soldOut++; continue; }
                stock[target]--;
                confirmed[target]++;
                if (!primaries.Contains("db-2") && !split) stock["db-2"] = stock["db-1"];
            }
        }
    }
    int sold = confirmed["db-1"] + confirmed["db-2"];
    Console.WriteLine($"  orders confirmed by db-1: {confirmed["db-1"]}   by db-2: {confirmed["db-2"]}   told sold out: {soldOut}   failed: {failed}");
    Console.WriteLine($"  linen throws: {Stock} in stock, {sold} sold -> oversold by {sold - Stock}");
    Console.WriteLine($"  primaries after the network healed: {string.Join(", ", primaries)}   <- split brain\n");
}

static void RaftRun()
{
    Console.WriteLine("B. Three voters, Raft-style elections (the fix)");
    var c = new Cluster();
    int crashAt = 100, restartAt = 200, splitAt = 300, healAt = 600, end = 700;
    Node? crashed = null;
    var confirmed = new HashSet<(int, int)>();
    int unconfirmed = 0, refused = 0, twoLeaderTicks = 0, staleConfirmed = 0, nextOrder = 1;
    for (int t = 0; t < end; t++)
    {
        var leaders = c.Nodes.Where(n => n.Alive && n.Role == "leader").ToList();
        if (t == crashAt)
        {
            crashed = leaders[0];
            crashed.Alive = false;
            Console.WriteLine($"  {Ms(t)}  {crashed.Name} (the leader) crashes");
        }
        if (t == restartAt)
        {
            crashed!.Alive = true; crashed.Role = "follower";
            crashed.ResetTimer();
            Console.WriteLine($"  {Ms(t)}  {crashed.Name} restarts as a follower, still in term {crashed.Term}");
        }
        if (t == splitAt)
        {
            c.CutOff = leaders[0].Zone;
            Console.WriteLine($"  {Ms(t)}  network split: zone {c.CutOff} ({leaders[0].Name}, the leader) is cut off");
        }
        if (t == healAt)
        {
            c.CutOff = null;
            Console.WriteLine($"  {Ms(t)}  network healed");
        }
        foreach (var n in c.Nodes)
            if (n.Alive && n.Role == "leader" && t % Heartbeat == 0) c.Replicate(n, t);
        foreach (var n in c.Nodes)
        {
            if (n.Alive && n.Role != "leader")
            {
                n.Timer--;
                if (n.Timer <= 0) c.Election(n, t);
            }
        }
        if (t % OrderEvery == 10)
        {
            foreach (int zone in new[] { 1, 2, 3 })
            {
                var options = c.Nodes.Where(n => n.Alive && n.Role == "leader" && c.SameSide(zone, n.Zone)).ToList();
                if (options.Count == 0) { refused++; continue; }
                var leader = options.MaxBy(n => n.Term)!;
                var order = (leader.Term, nextOrder++);
                leader.Log.Add(order);
                if (c.Replicate(leader, t) >= c.Majority)
                {
                    confirmed.Add(order);
                    int newest = c.Nodes.Where(n => n.Alive && n.Role == "leader").Max(n => n.Term);
                    if (leader.Term < newest) staleConfirmed++;
                }
                else unconfirmed++;
            }
        }
        if (c.Nodes.Count(n => n.Alive && n.Role == "leader") > 1) twoLeaderTicks++;
    }
    var final = c.Nodes.First(n => n.Role == "leader");
    int lost = confirmed.Count(o => !final.Log.Contains(o));
    Console.WriteLine($"  orders confirmed: {confirmed.Count}   not confirmed (asked to retry): {unconfirmed}   refused (no leader): {refused}   confirmed then lost: {lost}");
    Console.WriteLine($"  time with two servers calling themselves leader: {twoLeaderTicks * TickMs:N0} ms; orders the old one confirmed: {staleConfirmed}");
    Console.WriteLine("  leader of each term: " + string.Join(", ", c.Leaders.OrderBy(kv => kv.Key).Select(kv => $"term {kv.Key} {kv.Value}")) + "\n");
}

static void Sizes()
{
    Console.WriteLine("C. How many voters?");
    Console.WriteLine("  voters   majority   can lose");
    for (int n = 1; n < 7; n++)
    {
        int majority = n / 2 + 1;
        string note = n % 2 == 0 ? "   <- no better than one less" : "";
        Console.WriteLine($"  {n,6}   {majority,8}   {n - majority,8}{note}");
    }
}

static class Settings
{
    public const int TickMs = 10;
    public const int Heartbeat = 5;
    public const int MinTimeout = 15, Spread = 16;
    public const int OrderEvery = 20;
    public const int Stock = 14;
}

class Lcg(uint seed)
{
    uint state = seed;
    public int Next(int n) { unchecked { state = 1664525u * state + 1013904223u; } return (int)((state >> 16) % (uint)n); }
}

class Node(string name, int zone, Lcg rng)
{
    public string Name = name;
    public int Zone = zone;
    public bool Alive = true;
    public string Role = "follower";
    public int Term;
    public string? VotedFor;
    public List<(int Term, int Id)> Log = [];
    public int Timer;

    public void ResetTimer() => Timer = Settings.MinTimeout + rng.Next(Settings.Spread);
    public (int, int) Last() => (Log.Count > 0 ? Log[^1].Term : 0, Log.Count);
    public static bool AtLeast((int, int) a, (int, int) b) => a.Item1 > b.Item1 || (a.Item1 == b.Item1 && a.Item2 >= b.Item2);
}

class Cluster
{
    public List<Node> Nodes;
    public int Majority;
    public int? CutOff;
    public SortedDictionary<int, string> Leaders = [];

    public Cluster()
    {
        var rng = new Lcg(2718);
        Nodes = [];
        foreach (int i in new[] { 1, 2, 3 }) { var n = new Node($"db-{i}", i, rng); n.ResetTimer(); Nodes.Add(n); }
        Majority = Nodes.Count / 2 + 1;
    }

    public bool SameSide(int a, int b) => CutOff is null || (a == CutOff) == (b == CutOff);
    bool Reachable(Node a, Node b) => a.Alive && b.Alive && SameSide(a.Zone, b.Zone);
    List<Node> Peers(Node node) => Nodes.Where(p => p != node && Reachable(node, p)).ToList();

    void StepDown(Node node, int term, int t, string why)
    {
        if (node.Role == "leader") Console.WriteLine($"  t={t * Settings.TickMs,5:N0} ms  {node.Name} {why} -> steps down to follower");
        node.Term = term; node.VotedFor = null; node.Role = "follower";
        node.ResetTimer();
    }

    public int Replicate(Node leader, int t)
    {
        int holders = 1;
        foreach (var p in Peers(leader))
        {
            if (p.Term > leader.Term) { StepDown(leader, p.Term, t, $"hears about term {p.Term}"); return 0; }
            if (p.Role == "leader") StepDown(p, leader.Term, t, $"hears from term {leader.Term}'s leader");
            else if (p.Term < leader.Term) { p.Term = leader.Term; p.VotedFor = null; p.Role = "follower"; }
            int dropped = p.Log.Count(e => !leader.Log.Contains(e));
            if (dropped > 0) Console.WriteLine($"  t={t * Settings.TickMs,5:N0} ms  {p.Name} copies term {leader.Term}'s log; drops {dropped} unconfirmed orders");
            p.Log = [.. leader.Log];
            p.ResetTimer();
            holders++;
        }
        return holders;
    }

    public void Election(Node cand, int t)
    {
        cand.Role = "candidate"; cand.Term++; cand.VotedFor = cand.Name;
        int votes = 1;
        foreach (var p in Peers(cand))
        {
            if (cand.Term > p.Term) StepDown(p, cand.Term, t, $"sees term {cand.Term}");
            if ((p.VotedFor is null || p.VotedFor == cand.Name) && Node.AtLeast(cand.Last(), p.Last()))
            {
                p.VotedFor = cand.Name;
                p.ResetTimer();
                votes++;
            }
        }
        if (votes >= Majority)
        {
            cand.Role = "leader";
            if (Leaders.ContainsKey(cand.Term)) throw new InvalidOperationException("two leaders in one term");
            Leaders[cand.Term] = cand.Name;
            Console.WriteLine($"  t={t * Settings.TickMs,5:N0} ms  {cand.Name} times out -> asks for votes in term {cand.Term} -> {votes} of {Nodes.Count} -> leader");
            Replicate(cand, t);
        }
        else { cand.Role = "follower"; cand.ResetTimer(); }
    }
}
