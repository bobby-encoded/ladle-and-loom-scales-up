using System.Globalization;
using static Settings;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

Console.WriteLine($"Mug pair restock: {Stock} in stock, {Checkouts} checkouts, every {DeclineEvery}st card declined,");
Console.WriteLine($"a storefront server restarts during checkout {RestartAt}\n");
Console.WriteLine("1. charge, then reserve (no undo)");
ChargeThenReserve(refundOnError: false);
Console.WriteLine("\n2. charge, then reserve, refund in the same request");
ChargeThenReserve(refundOnError: true);
Console.WriteLine("\n3. two-phase commit; the coordinator crashes after everyone votes yes");
TwoPhaseCommit();
Console.WriteLine("\n4. saga: create, reserve, authorize, confirm, capture; undo from a saga log");
RunAllSagas();

static bool Declined(int n) => n % DeclineEvery == 0;

static void Row(string label, int value, string note = "") => Console.WriteLine($"  {label,-34}{value,5}{note}");

static void ChargeThenReserve(bool refundOnError)
{
    int stock = Stock, confirmed = 0, cardsDeclined = 0, refunds = 0, chargedForNothing = 0, firstSoldOut = 0;
    for (int n = 1; n <= Checkouts; n++)
    {
        if (Declined(n)) { cardsDeclined++; continue; }
        if (n == RestartAt) { chargedForNothing++; continue; }
        if (stock > 0) { stock--; confirmed++; }
        else if (refundOnError) refunds++;
        else
        {
            chargedForNothing++;
            if (firstSoldOut == 0) firstSoldOut = FirstOrder + n;
        }
    }
    Row("orders confirmed", confirmed);
    Row("cards declined", cardsDeclined);
    Row("refunds issued", refunds);
    Row("charged for nothing", chargedForNothing, chargedForNothing > 0 ? "   <- money taken, no mug" : "");
    if (!refundOnError) Row("first sold-out order charged", firstSoldOut);
}

static void TwoPhaseCommit()
{
    int stock = Stock, confirmed = 0, waited = 0, gaveUp = 0, longest = 0;
    int? lockReleasedAt = null;
    for (int n = 1; n <= Checkouts; n++)
    {
        int now = n * ArriveEvery;
        if (lockReleasedAt is int released && now < released)
        {
            int wait = released - now;
            if (wait > GiveUpAfter) { gaveUp++; continue; }
            waited++;
            longest = Math.Max(longest, wait);
        }
        bool votesYes = stock > 0 && !Declined(n);
        if (!votesYes) continue;
        stock--;
        if (n == RestartAt)
        {
            lockReleasedAt = now + CoordinatorDown;
        }
        confirmed++;
    }
    Row("orders confirmed", confirmed);
    Row("charged for nothing", 0);
    Row("mug stock row locked (seconds)", CoordinatorDown, "   <- in doubt, coordinator down");
    Row("checkouts that waited", waited, $"   (longest {longest} s)");
    Row("shoppers who gave up after 30 s", gaveUp, "   <- stuck at the spinner");
}

static string RunSaga(Shop shop, List<(int order, string step, string result)> log, int n, int start = 0,
                      List<string>? trace = null, string? crashAfter = null)
{
    int order = FirstOrder + n;
    for (int i = start; i < Steps.Length; i++)
    {
        string step = Steps[i];
        string result = shop.Do(order, step, n);
        log.Add((order, step, result));
        trace?.Add($"    {step,-22}{result}");
        if (result != "ok")
        {
            for (int j = i - 1; j >= 0; j--)
            {
                shop.Undo(order, Steps[j]);
                log.Add((order, "undo " + Steps[j], "ok"));
                trace?.Add($"    undo: {Undo[Steps[j]],-16}ok");
            }
            log.Add((order, "end", "compensated"));
            return result == "sold out" ? "sold out" : "declined";
        }
        if (step == crashAfter)
        {
            trace?.Add("    -- storefront restarts --");
            return "crashed";
        }
    }
    log.Add((order, "end", "done"));
    return "confirmed";
}

static int Recover(Shop shop, List<(int order, string step, string result)> log, int n, List<string> trace)
{
    int order = FirstOrder + n;
    var records = log.Where(r => r.order == order).ToList();
    if (records[^1].step == "end") return 0;
    int lastDone = records.Where(r => Steps.Contains(r.step) && r.result == "ok").Max(r => Array.IndexOf(Steps, r.step));
    string resume = Steps[lastDone + 1];
    bool forward = Array.IndexOf(Steps, resume) <= Array.IndexOf(Steps, Pivot) && records.All(r => r.result == "ok");
    trace.Add(forward ? $"    recovery reads the saga log: resume at \"{resume}\"" : "    recovery: compensate");
    RunSaga(shop, log, n, start: lastDone + 1, trace: trace);
    return 1;
}

static void RunAllSagas()
{
    var shop = new Shop();
    var log = new List<(int order, string step, string result)>();
    var outcomes = new Dictionary<string, int> { ["confirmed"] = 0, ["sold out"] = 0, ["declined"] = 0 };
    var traces = new SortedDictionary<int, (string why, List<string> lines)>();
    int firstSoldOut = 0, recovered = 0;
    for (int n = 1; n <= Checkouts; n++)
    {
        var trace = new List<string>();
        string outcome = RunSaga(shop, log, n, trace: trace, crashAfter: n == RestartAt ? "authorize payment" : null);
        if (outcome == "crashed")
        {
            recovered += Recover(shop, log, n, trace);
            outcome = "confirmed";
        }
        outcomes[outcome]++;
        if (outcome == "sold out" && firstSoldOut == 0)
        {
            firstSoldOut = n;
            traces[n] = ("sold out", trace);
        }
        if (n == DeclineEvery || n == RestartAt)
            traces[n] = (n == DeclineEvery ? "card declined" : "storefront restarts mid-saga", trace);
    }
    int chargedForNothing = shop.Captured.Count(o => shop.Status[o] != "confirmed");
    int stockLeaked = shop.Held.Keys.Count(o => shop.Status[o] != "confirmed");
    foreach (var (n, (why, lines)) in traces)
    {
        Console.WriteLine($"  trace, order {FirstOrder + n} ({why}):");
        Console.WriteLine(string.Join("\n", lines));
    }
    Row("orders confirmed", outcomes["confirmed"]);
    Row("turned away sold out, not charged", outcomes["sold out"]);
    Row("declined, stock released", outcomes["declined"]);
    Row("sagas finished from the log", recovered);
    Row("charged for nothing", chargedForNothing);
    Row("stock held with no order", stockLeaked);
}

class Shop
{
    public int Stock = Settings.Stock;
    public Dictionary<int, int> Held = new();
    public Dictionary<int, bool> Authorized = new();
    public HashSet<int> Captured = new();
    public Dictionary<int, string> Status = new();

    public string Do(int order, string step, int n)
    {
        switch (step)
        {
            case "create order": Status[order] = "pending"; break;
            case "reserve stock":
                if (Stock == 0) return "sold out";
                Stock--; Held[order] = 1; break;
            case "authorize payment":
                if (n % Settings.DeclineEvery == 0) return "declined";
                Authorized[order] = true; break;
            case "confirm order": Status[order] = "confirmed"; break;
            case "capture payment": Captured.Add(order); break;
        }
        return "ok";
    }

    public void Undo(int order, string step)
    {
        switch (step)
        {
            case "reserve stock": Stock += Held[order]; Held.Remove(order); break;
            case "authorize payment": Authorized.Remove(order); break;
            case "create order": Status[order] = "cancelled"; break;
        }
    }
}

static class Settings
{
    public const int Stock = 150;
    public const int Checkouts = 190;
    public const int DeclineEvery = 31;
    public const int RestartAt = 97;
    public const int FirstOrder = 6000;
    public const int ArriveEvery = 2;
    public const int CoordinatorDown = 90;
    public const int GiveUpAfter = 30;

    public static readonly string[] Steps = ["create order", "reserve stock", "authorize payment", "confirm order", "capture payment"];
    public static readonly Dictionary<string, string> Undo = new()
    {
        ["create order"] = "cancel order", ["reserve stock"] = "release stock", ["authorize payment"] = "void authorization",
    };
    public const string Pivot = "confirm order";
}
