using System.Globalization;
using static Week;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

var week = TheWeek();
var truth = NetRevenue(week);
var refunds = week.Count(o => o.Refunded);
using var calls = Lcg(CallSeed).GetEnumerator();
Console.WriteLine($"Ladle & Loom, one week: {Orders} orders, {refunds} refunded."
    + $" A network call takes {CallMs} ms and fails {CallFailsPer1000} time in 1,000\n");
OrderPage();
Console.WriteLine("The weekly sales report: every order, with what was paid");
OneCallPerOrder(week, calls);
InBatches(week, calls);
var (delivered, duplicates, refundFirst) = AsDelivered(PaymentEvents(week));
ReadModel(delivered, truth);
Feeding(delivered, duplicates, refundFirst, truth);

record Order(int OrderId, long TotalCents, bool Refunded);

record PaymentEvent(int OrderId, string Status, long AmountCents, int Version);

static class Week
{
    static readonly long[] PricesCents = [6450, 11900, 2400, 1800, 3200, 24900];
    static readonly int[] Popularity = [3, 1, 6, 5, 4, 1];
    public const int Orders = 2800;
    public const ulong RefundsPer100 = 3;
    public const int CallMs = 40;
    public const int GatewayTimeoutS = 30;
    public const ulong CallFailsPer1000 = 1;
    public const int Batch = 500;
    public const ulong DuplicatesPer100 = 1;
    public const ulong RefundFirstPer100 = 25;
    public const int NotYetApplied = 12;
    public const ulong Seed = 1408;
    public const ulong CallSeed = 6157;
    public const ulong DeliverySeed = 3141;

    public static IEnumerable<ulong> Lcg(ulong seed)
    {
        var x = seed;
        while (true)
        {
            unchecked { x = x * 6364136223846793005UL + 1442695040888963407UL; }
            yield return x >> 33;
        }
    }

    static ulong Next(IEnumerator<ulong> numbers)
    {
        numbers.MoveNext();
        return numbers.Current;
    }

    static List<long> Shelf() =>
        PricesCents.Zip(Popularity).SelectMany(pair => Enumerable.Repeat(pair.First, pair.Second)).ToList();

    public static List<Order> TheWeek()
    {
        using var numbers = Lcg(Seed).GetEnumerator();
        var prices = Shelf();
        var orders = new List<Order>();
        for (var i = 0; i < Orders; i++)
        {
            var price = prices[(int)(Next(numbers) % (ulong)prices.Count)];
            var qty = 1 + (long)(Next(numbers) % 2);
            var refunded = Next(numbers) % 100 < RefundsPer100;
            orders.Add(new Order(5001 + i, price * qty, refunded));
        }
        return orders;
    }

    static string Money(long cents) =>
        "$" + (cents / 100).ToString("N0", CultureInfo.InvariantCulture) + "." + (cents % 100).ToString("D2");

    public static long NetRevenue(List<Order> orders) => orders.Where(o => !o.Refunded).Sum(o => o.TotalCents);

    static int FailedCalls(int calls, IEnumerator<ulong> numbers)
    {
        var failed = 0;
        for (var i = 0; i < calls; i++)
            if (Next(numbers) % 1000 < CallFailsPer1000) failed++;
        return failed;
    }

    static double Seconds(int calls) => calls * CallMs / 1000.0;

    public static void OrderPage()
    {
        Console.WriteLine("The order page: one order, looked up by its ID");
        Console.WriteLine($"  ask ordering, payments and stock, then stitch     2 network calls, {2 * CallMs} ms");
        Console.WriteLine("  if payments is down                               the page shows the order, without payment status\n");
    }

    public static void OneCallPerOrder(List<Order> orders, IEnumerator<ulong> numbers)
    {
        var calls = orders.Count + PricesCents.Length;
        var failed = FailedCalls(calls, numbers);
        Console.WriteLine("1. ask the services, one call per order");
        Console.WriteLine($"  network calls                    {calls,6}");
        Console.WriteLine($"  time, one after another          {Seconds(calls),6:F1} s   (the gateway gives up at {GatewayTimeoutS} s)");
        Console.WriteLine($"  calls that failed                {failed,6}   (one is enough to lose the report)");
        Console.WriteLine("  if payments is down                         no report\n");
    }

    public static void InBatches(List<Order> orders, IEnumerator<ulong> numbers)
    {
        var pages = (orders.Count + Batch - 1) / Batch;
        var calls = pages + 1;
        var failed = FailedCalls(calls, numbers);
        Console.WriteLine($"2. ask the services, {Batch} orders per call");
        Console.WriteLine($"  network calls                    {calls,6}");
        Console.WriteLine($"  time, one after another          {Seconds(calls),6:F1} s");
        Console.WriteLine($"  calls that failed                {failed,6}");
        Console.WriteLine("  if payments is down                         no report\n");
    }

    public static List<PaymentEvent> PaymentEvents(List<Order> orders)
    {
        var events = new List<PaymentEvent>();
        foreach (var o in orders)
        {
            events.Add(new PaymentEvent(o.OrderId, "captured", o.TotalCents, 1));
            if (o.Refunded) events.Add(new PaymentEvent(o.OrderId, "refunded", o.TotalCents, 2));
        }
        return events;
    }

    public static (List<PaymentEvent> Delivered, int Duplicates, int RefundFirst) AsDelivered(List<PaymentEvent> events)
    {
        using var numbers = Lcg(DeliverySeed).GetEnumerator();
        var delivered = new List<PaymentEvent>();
        var held = new Dictionary<int, PaymentEvent>();
        int duplicates = 0, refundFirst = 0;
        var refundedIds = events.Where(e => e.Status == "refunded").Select(e => e.OrderId).ToHashSet();
        foreach (var e in events)
        {
            if (e.Status == "captured" && refundedIds.Contains(e.OrderId) && Next(numbers) % 100 < RefundFirstPer100)
            {
                held[e.OrderId] = e;
                refundFirst++;
                continue;
            }
            delivered.Add(e);
            if (held.Remove(e.OrderId, out var late)) delivered.Add(late);
            if (Next(numbers) % 100 < DuplicatesPer100)
            {
                delivered.Add(e);
                duplicates++;
            }
        }
        return (delivered, duplicates, refundFirst);
    }

    static long AddUpDeltas(IEnumerable<PaymentEvent> delivered) =>
        delivered.Sum(e => e.Status == "captured" ? e.AmountCents : -e.AmountCents);

    static long LastOneWins(IEnumerable<PaymentEvent> delivered)
    {
        var latest = new Dictionary<int, PaymentEvent>();
        foreach (var e in delivered) latest[e.OrderId] = e;
        return latest.Values.Where(e => e.Status == "captured").Sum(e => e.AmountCents);
    }

    static long HighestVersionWins(IEnumerable<PaymentEvent> delivered)
    {
        var latest = new Dictionary<int, PaymentEvent>();
        foreach (var e in delivered)
            if (!latest.TryGetValue(e.OrderId, out var seen) || e.Version > seen.Version) latest[e.OrderId] = e;
        return latest.Values.Where(e => e.Status == "captured").Sum(e => e.AmountCents);
    }

    public static void ReadModel(List<PaymentEvent> delivered, long truth)
    {
        var applied = delivered.Take(delivered.Count - NotYetApplied);
        var behind = truth - HighestVersionWins(applied);
        Console.WriteLine("3. a read model: the report's own table, kept up to date by payment events");
        Console.WriteLine($"  network calls when the report runs {0,4}");
        Console.WriteLine("  time                                        one query on one table");
        Console.WriteLine($"  events not yet applied at 9:00   {NotYetApplied,6}   (the report is {Money(Math.Abs(behind))} behind, and says so)");
        Console.WriteLine("  if payments is down                         the report still answers, as of the last event applied\n");
    }

    public static void Feeding(List<PaymentEvent> delivered, int duplicates, int refundFirst, long truth)
    {
        Console.WriteLine($"Feeding the read model: {delivered.Count} events arrive, {duplicates} of them twice,"
            + $" {refundFirst} refunds ahead of their payment");
        (string Label, Func<IEnumerable<PaymentEvent>, long> Total)[] ways =
        [
            ("a. delta events, added up as they arrive", AddUpDeltas),
            ("b. state events, the last to arrive wins", LastOneWins),
            ("c. state events with a version, highest wins", HighestVersionWins),
        ];
        foreach (var (label, total) in ways)
        {
            var revenue = total(delivered);
            Console.WriteLine($"  {label,-46}{Money(revenue),12}   off by {Money(Math.Abs(revenue - truth))}");
        }
        Console.WriteLine($"  {"the payments service itself",-46}{Money(truth),12}");
    }
}
