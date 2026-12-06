using System.Globalization;
using static Settings;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

int rejectedCount = Enumerable.Range(1, Checkouts).Count(Rejected);
Console.WriteLine($"Tuesday's deploy: {Checkouts} checkouts, {Restarts.Length} restarts ({InFlight} checkouts in flight each), {rejectedCount} rejected by the database\n");
Report("1. save, then publish (as deployed)", 1);
Report("2. publish, then save (the first fix)", 2);
Report("3. outbox in the same transaction, relay publishes", 3);

static bool Cut(int n) => Restarts.Any(r => r <= n && n < r + InFlight);

static bool Rejected(int n) => n % 40 == 0;

static (HashSet<int> Orders, List<Event> Broker) Run(int version)
{
    var orders = new HashSet<int>();
    var broker = new List<Event>();
    var outbox = new List<OutboxRow>();
    for (int n = 1; n <= Checkouts; n++)
    {
        int orderId = FirstOrder + n - 1;
        var ev = new Event(n, orderId, "order-placed");
        if (version == 1)
        {
            if (Rejected(n)) continue;
            orders.Add(orderId);
            if (Cut(n)) continue;
            broker.Add(ev);
        }
        else if (version == 2)
        {
            broker.Add(ev);
            if (Cut(n) || Rejected(n)) continue;
            orders.Add(orderId);
        }
        else
        {
            if (Rejected(n)) continue;
            orders.Add(orderId);
            outbox.Add(new OutboxRow(n, orderId));
        }
        if (version == 3 && n % RelayEvery == 0)
            Relay(outbox, broker, restarted: n == RelayRestart);
    }
    if (version == 3) Relay(outbox, broker, restarted: false);
    return (orders, broker);
}

static void Relay(List<OutboxRow> outbox, List<Event> broker, bool restarted)
{
    var batch = outbox.Where(row => !row.Published).ToList();
    foreach (var row in batch) broker.Add(new Event(row.EventId, row.OrderId, "order-placed"));
    if (restarted) return;
    foreach (var row in batch) row.Published = true;
}

static List<int> Consume(List<Event> broker)
{
    var seen = new HashSet<int>();
    var handled = new List<int>();
    foreach (var ev in broker)
    {
        if (!seen.Add(ev.EventId)) continue;
        handled.Add(ev.OrderId);
    }
    return handled;
}

static void Report(string title, int version)
{
    var (orders, broker) = Run(version);
    var handled = Consume(broker);
    var announced = handled.ToHashSet();
    int lost = orders.Count(o => !announced.Contains(o));
    int ghosts = announced.Count(o => !orders.Contains(o));
    string maya =
        orders.Contains(Maya) && !announced.Contains(Maya) ? "saved and paid; no event, so no email and no parcel   <- lost"
        : announced.Contains(Maya) && !orders.Contains(Maya) ? "\"thanks for your order\" sent; no order in the database   <- ghost"
        : "saved and announced";
    Console.WriteLine(title);
    Console.WriteLine($"  maya, order {Maya}: {maya}");
    Console.WriteLine($"  orders saved: {orders.Count}   events sent: {broker.Count}   handled: {handled.Count}");
    Console.WriteLine($"  lost (order, no event): {lost}   ghosts (event, no order): {ghosts}   repeats dropped: {broker.Count - handled.Count}\n");
}

record Event(int EventId, int OrderId, string Type);

class OutboxRow(int eventId, int orderId)
{
    public int EventId { get; } = eventId;
    public int OrderId { get; } = orderId;
    public bool Published { get; set; }
}

static class Settings
{
    public const int Checkouts = 240, FirstOrder = 4401;
    public const int Maya = 4471;
    public static readonly int[] Restarts = [70, 150, 220];
    public const int InFlight = 3;
    public const int RelayEvery = 10;
    public const int RelayRestart = 150;
}
