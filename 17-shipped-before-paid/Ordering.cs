using System.Globalization;
using System.Text;
using static Settings;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

Console.WriteLine($"The email service, Monday 18:00 to Tuesday 18:00: {Partitions} partitions; one consumer stuck from {Hhmm(StallStart)} to {Hhmm(StallEnd)}\n");
Report("1. payments keys by payment ID (as deployed)", 2, Partitions);
Report("2. one partition for everything", 2, 1);
Report("3. every event keyed by order ID", 3, Partitions);
Console.WriteLine("Contract check: every order event is keyed by its order ID");
ContractCheck("orders", "order-placed", 3);
ContractCheck("payments v2", "payment-captured", 2);
ContractCheck("payments v3", "payment-captured", 3);
ContractCheck("orders", "order-shipped", 3);

static uint Fnv1a(string text)
{
    uint h = 0x811C9DC5;
    foreach (byte b in Encoding.UTF8.GetBytes(text)) { h ^= b; unchecked { h *= 0x01000193; } }
    return h;
}

static int? ShipTime(int placed, Lcg rng)
{
    int t = placed + rng.Between(90, 240) * 60;
    if (!(t % Day >= 8 * 3600 && t % Day < 17 * 3600))
    {
        int nextMorning = (t / Day + (t % Day >= 17 * 3600 ? 1 : 0)) * Day + 8 * 3600;
        t = nextMorning + rng.Between(0, 180) * 60;
    }
    return t < End ? t : null;
}

static List<(string Id, int Placed, int Paid, int? Shipped)> Orders()
{
    var rng = new Lcg(14);
    int t = Start, n = 5001;
    var result = new List<(string Id, int Placed, int Paid, int? Shipped)>();
    while (t < Day + 17 * 3600)
    {
        result.Add((n.ToString(), t, t + 4, ShipTime(t, rng)));
        bool quiet = t % Day >= 23 * 3600 || t % Day < 7 * 3600;
        t += quiet ? rng.Between(900, 2400) : rng.Between(60, 240);
        n++;
    }
    result.Add((Leo, 21 * 3600 + 12 * 60, 21 * 3600 + 12 * 60 + 35, Day + 14 * 3600 + 40 * 60));
    return result.OrderBy(o => o.Placed).ToList();
}

static Message Produce(string orderId, string ev, int paymentsVersion)
{
    string key = ev == "payment-captured" && paymentsVersion == 2
        ? $"pay-{orderId}"
        : orderId;
    return new Message(key, orderId, ev);
}

static (Dictionary<string, List<(int At, string Email)>> Received, int Wrong, int Held, int Total) Replay(int paymentsVersion, int partitions)
{
    var events = new List<(int At, Message Msg)>();
    foreach (var (id, placed, paid, shipped) in Orders())
    {
        int?[] times = [placed, paid, shipped];
        for (int i = 0; i < Events.Length; i++)
            if (times[i] is int at) events.Add((at, Produce(id, Events[i], paymentsVersion)));
    }
    events = events.OrderBy(e => e.At).ToList();
    long stuck = Fnv1a($"pay-{Leo}") % (uint)partitions;
    var free = new int[partitions];
    var sent = new List<(int At, int Seq, string OrderId, string Email)>();
    int held = 0;
    foreach (var (at, msg) in events)
    {
        int p = (int)(Fnv1a(msg.Key) % (uint)partitions);
        int start = Math.Max(at, free[p]);
        if (p == stuck && start >= StallStart && start < StallEnd)
            start = StallEnd;
        if (start - at > 3600) held++;
        free[p] = start + EmailSeconds;
        sent.Add((free[p], sent.Count, msg.OrderId, Email(msg.Type)));
    }
    var received = new Dictionary<string, List<(int At, string Email)>>();
    foreach (var s in sent.OrderBy(s => s.At).ThenBy(s => s.Seq))
    {
        if (!received.TryGetValue(s.OrderId, out var list)) received[s.OrderId] = list = [];
        list.Add((s.At, s.Email));
    }
    string[] expected = ["placed", "paid", "shipped"];
    int wrong = received.Values.Count(got => !got.Select(g => g.Email).SequenceEqual(expected.Take(got.Count)));
    return (received, wrong, held, events.Count);
}

static string Email(string type) => type switch
{
    "order-placed" => "placed",
    "payment-captured" => "paid",
    _ => "shipped",
};

static string Hhmm(int seconds) => $"{(seconds < Day ? "Mon" : "Tue")} {seconds % Day / 3600:D2}:{seconds % 3600 / 60:D2}";

static void Report(string title, int paymentsVersion, int partitions)
{
    var (received, wrong, held, total) = Replay(paymentsVersion, partitions);
    var leoEmails = received[Leo];
    string leo = string.Join("  ", leoEmails.Select(e => $"{Hhmm(e.At)} {e.Email}"));
    string flag = leoEmails.Select(e => e.Email).SequenceEqual(["placed", "paid", "shipped"]) ? "" : "   <- out of order";
    Console.WriteLine(title);
    Console.WriteLine($"  leo, order 2718: {leo}{flag}");
    Console.WriteLine($"  orders with emails out of order: {wrong} of {received.Count}");
    Console.WriteLine($"  emails more than an hour late:   {held} of {total}\n");
}

static void ContractCheck(string producer, string ev, int paymentsVersion)
{
    var msg = Produce("9001", ev, paymentsVersion);
    var problems = new List<string>();
    if (msg.Key != msg.OrderId) problems.Add("key must be the order ID");
    if (!Events.Contains(msg.Type)) problems.Add("unknown event type");
    string result = problems.Count == 0 ? "ok" : "FAIL: " + string.Join(", ", problems);
    Console.WriteLine($"  {producer,-13}{ev,-18}key={msg.Key,-10}{result}");
}

record Message(string Key, string OrderId, string Type);

class Lcg(long seed)
{
    long state = seed;
    public int Between(int low, int high)
    {
        state = (state * 1103515245 + 12345) % (1L << 31);
        return low + (int)(state % (high - low + 1));
    }
}

static class Settings
{
    public const int Partitions = 4;
    public const int Day = 24 * 3600;
    public const int StallStart = 21 * 3600 + 5 * 60, StallEnd = Day + 15 * 3600 + 25 * 60;
    public const int Start = 18 * 3600, End = Day + 18 * 3600;
    public const int EmailSeconds = 1;
    public const string Leo = "2718";
    public static readonly string[] Events = ["order-placed", "payment-captured", "order-shipped"];
}
