using System.Globalization;
using static Settings;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

var kinds = Day();
string[] names = ["slow", "lost ack", "crash after", "crash before"];
Console.WriteLine($"A normal autumn day: {Messages} take-payment messages, delivered at least once");
Console.WriteLine("  " + string.Join(", ", names.Select(k => $"{k}: {kinds.Count(x => x == k)}")) + "\n");
Report("1. charge on every delivery", ChargeEveryTime);
Report("2. check for a payment row, then charge", CheckThenCharge);
Report("3. ack on receipt (at most once)", ChargeEveryTime, ackOnReceipt: true);
Report("4. idempotency key: unique claim, same key to the provider", WithIdempotencyKey);

static List<string> Day()
{
    ulong x = Seed;
    var kinds = new List<string>();
    for (int n = 1; n <= Messages; n++)
    {
        unchecked { x = x * 6364136223846793005UL + 1442695040888963407UL; }
        ulong r = (x >> 33) % 1000;
        string kind = r < 15 ? "slow" : r < 25 ? "lost ack" : r < 30 ? "crash after" : r < 35 ? "crash before" : "normal";
        kinds.Add(n == LeoMessage ? "slow" : kind);
    }
    return kinds;
}

static int OrderOf(int n) => n == LeoMessage ? LeoOrder : 8000 + n;

static IEnumerable<string> ChargeEveryTime(int order, Payments db, Provider provider)
{
    yield return "before card call";
    string paymentId = provider.Charge(order);
    yield return "after card call";
    db.Rows.Add(new Row(order, null, "done", paymentId));
}

static IEnumerable<string> CheckThenCharge(int order, Payments db, Provider provider)
{
    if (db.HasOrder(order)) yield break;
    yield return "before card call";
    string paymentId = provider.Charge(order);
    yield return "after card call";
    db.Rows.Add(new Row(order, null, "done", paymentId));
}

static IEnumerable<string> WithIdempotencyKey(int order, Payments db, Provider provider)
{
    string key = $"order-{order}-payment";
    var row = db.Claim(key, order);
    if (row.Status == "done") yield break;
    yield return "before card call";
    string paymentId = provider.Charge(order, key);
    yield return "after card call";
    row.Status = "done";
    row.PaymentId = paymentId;
}

static bool Advance(IEnumerator<string> gen, string? to)
{
    while (gen.MoveNext())
        if (gen.Current == to) return true;
    return false;
}

static (Payments, Provider, int) Run(Func<int, Payments, Provider, IEnumerable<string>> handler, bool ackOnReceipt)
{
    var db = new Payments();
    var provider = new Provider();
    int deliveries = 0;
    var kinds = Day();
    for (int n = 1; n <= Messages; n++)
    {
        string kind = kinds[n - 1];
        int order = OrderOf(n);
        var first = handler(order, db, provider).GetEnumerator();
        deliveries++;
        bool redeliver = !ackOnReceipt;
        IEnumerator<string> Again() { deliveries++; return handler(order, db, provider).GetEnumerator(); }
        if (kind == "normal") Advance(first, null);
        else if (kind == "slow")
        {
            Advance(first, "before card call");
            if (redeliver) Advance(Again(), null);
            Advance(first, null);
        }
        else if (kind == "lost ack")
        {
            Advance(first, null);
            if (redeliver) Advance(Again(), null);
        }
        else
        {
            Advance(first, kind == "crash after" ? "after card call" : "before card call");
            if (redeliver) Advance(Again(), null);
        }
    }
    return (db, provider, deliveries);
}

static void Report(string title, Func<int, Payments, Provider, IEnumerable<string>> handler, bool ackOnReceipt = false)
{
    var (db, provider, deliveries) = Run(handler, ackOnReceipt);
    var charges = new Dictionary<int, int>();
    foreach (var (_, order) in provider.Charges) charges[order] = charges.GetValueOrDefault(order) + 1;
    var recorded = db.Rows.Where(r => r.Status == "done").Select(r => r.Order).ToHashSet();
    int twice = charges.Values.Count(c => c > 1);
    int never = Enumerable.Range(1, Messages).Count(n => !charges.ContainsKey(OrderOf(n)));
    int noRecord = charges.Keys.Count(o => !recorded.Contains(o));
    int leo = charges.GetValueOrDefault(LeoOrder);
    Console.WriteLine(title);
    Console.WriteLine($"  {"deliveries",-34}{deliveries,5}");
    Console.WriteLine($"  {"card charges taken",-34}{provider.Charges.Count,5}");
    Console.WriteLine($"  {"customers charged twice",-34}{twice,5}{(twice > 0 ? "   <- rule 1 broken" : "")}");
    Console.WriteLine($"  {"orders never charged",-34}{never,5}{(never > 0 ? "   <- shipped for free" : "")}");
    Console.WriteLine($"  {"money taken, no payment record",-34}{noRecord,5}{(noRecord > 0 ? "   <- nobody knows" : "")}");
    Console.WriteLine($"  {"charges on leo, order 2718",-34}{leo,5}   (${leo * 119:F2})\n");
}

class Provider
{
    public List<(string paymentId, int order)> Charges = new();
    readonly Dictionary<string, string> byKey = new();

    public string Charge(int order, string? key = null)
    {
        if (key is not null && byKey.TryGetValue(key, out var existing))
            return existing;
        string paymentId = $"pay_{Charges.Count + 1}";
        Charges.Add((paymentId, order));
        if (key is not null) byKey[key] = paymentId;
        return paymentId;
    }
}

class Row(int order, string? key, string status, string? paymentId)
{
    public int Order = order;
    public string? Key = key;
    public string Status = status;
    public string? PaymentId = paymentId;
}

class Payments
{
    public List<Row> Rows = new();
    readonly Dictionary<string, Row> byKey = new();

    public bool HasOrder(int order) => Rows.Any(r => r.Order == order);

    public Row Claim(string key, int order)
    {
        if (!byKey.ContainsKey(key))
        {
            var row = new Row(order, key, "started", null);
            Rows.Add(row);
            byKey[key] = row;
        }
        return byKey[key];
    }
}

static class Settings
{
    public const int Messages = 400;
    public const int LeoMessage = 233, LeoOrder = 2718;
    public const ulong Seed = 2718;
}
