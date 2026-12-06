using System.Globalization;
using static Settings;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

Console.WriteLine($"Newsletter: {Newsletter:N0} emails at 5:00 pm. Order emails: {OrderEmails} a minute until 9:00 pm.");
Console.WriteLine($"One worker sends {PerWorker} a minute; the provider accepts {ProviderLimit:N0} a minute.\n");
Run("1. one queue, 4 workers (what happened on Friday)", split: false, fixedWorkers: 4);
Run("2. one queue, 40 workers (the first thing we tried)", split: false, fixedWorkers: 40);
Run("3. order emails first, newsletter bounded, workers scale on depth", split: true);

static string Clock(int minute)
{
    int total = 17 * 60 + minute;
    return $"{total / 60 - 12}:{total % 60:D2} pm";
}

static string Duration(int minutes) => minutes >= 60 ? $"{minutes / 60} h {minutes % 60} min" : $"{minutes} min";

static int Depth(LinkedList<Batch> queue) => queue.Sum(b => b.Count);

static List<Batch> Take(LinkedList<Batch> queue, int n)
{
    var taken = new List<Batch>();
    while (n > 0 && queue.Count > 0)
    {
        var first = queue.First!.Value;
        int k = Math.Min(n, first.Count);
        taken.Add(new Batch(first.Kind, first.Arrival, k));
        n -= k;
        if (k == first.Count) queue.RemoveFirst();
        else first.Count -= k;
    }
    return taken;
}

static int OldestOrderWait(LinkedList<Batch>[] queues, int now)
{
    foreach (var queue in queues)
        foreach (var b in queue)
            if (b.Kind == "order") return now - b.Arrival;
    return 0;
}

static void Run(string title, bool split, int fixedWorkers = 0)
{
    var orders = new LinkedList<Batch>();
    var bulk = new LinkedList<Batch>();
    var shared = orders;
    int newsletterLeft = Newsletter, worstWait = 0, mostQueued = 0;
    long rejected = 0;
    int? newsletterDone = null;
    Console.WriteLine(title);
    Console.WriteLine("   time       queued  workers   oldest order email waiting");

    int t = 0;
    while (t < PromoMinutes || orders.Count > 0 || bulk.Count > 0 || newsletterLeft > 0)
    {
        if (split)
        {
            int room = BulkBound - Depth(bulk);
            if (newsletterLeft > 0 && room > 0)
            {
                int n = Math.Min(room, newsletterLeft);
                bulk.AddLast(new Batch("news", t, n));
                newsletterLeft -= n;
            }
        }
        else if (newsletterLeft > 0)
        {
            shared.AddLast(new Batch("news", t, newsletterLeft));
            newsletterLeft = 0;
        }
        if (t < PromoMinutes) orders.AddLast(new Batch("order", t, OrderEmails));

        int queued = Depth(orders) + Depth(bulk);
        mostQueued = Math.Max(mostQueued, queued);
        int workers = split
            ? Math.Min(MaxWorkers, Math.Max(1, (queued + PerWorker - 1) / PerWorker))
            : fixedWorkers;

        int attempts = Math.Min(workers * PerWorker, queued);
        int accepted = Math.Min(attempts, ProviderLimit);
        rejected += attempts - accepted;
        var sent = Take(orders, accepted);
        sent.AddRange(Take(bulk, accepted - sent.Sum(b => b.Count)));
        foreach (var b in sent)
            if (b.Kind == "order") worstWait = Math.Max(worstWait, t + 1 - b.Arrival);
        if (newsletterDone is null && newsletterLeft == 0 && !orders.Concat(bulk).Any(b => b.Kind == "news"))
            newsletterDone = t + 1;

        t++;
        if (t % 30 == 0 && t <= 180)
        {
            int wait = OldestOrderWait([orders, bulk], t);
            Console.WriteLine($"   {Clock(t),7}  {Depth(orders) + Depth(bulk),8:N0}  {workers,7}   {Duration(wait)}");
        }
    }

    Console.WriteLine($"   worst wait for an order email: {Duration(worstWait)}");
    Console.WriteLine($"   most messages queued: {mostQueued:N0}   newsletter finished: {Clock(newsletterDone ?? 0)}"
                      + $"   rejected by the provider: {rejected:N0}\n");
}

class Batch(string kind, int arrival, int count)
{
    public string Kind { get; } = kind;
    public int Arrival { get; } = arrival;
    public int Count { get; set; } = count;
}

static class Settings
{
    public const int PerWorker = 300;
    public const int ProviderLimit = 1_500;
    public const int MaxWorkers = ProviderLimit / PerWorker;
    public const int Newsletter = 210_000;
    public const int OrderEmails = 30;
    public const int PromoMinutes = 240;
    public const int BulkBound = 2_000;
}
