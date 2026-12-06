using System.Globalization;
using static Settings;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

Console.WriteLine($"Ladle & Loom stock sync: lease {Lease} s, sync-1 paused {PauseTo - PauseFrom} s\n");
Run("1. lock with a lease only", checkBeforeWrite: false, useToken: false);
Run("2. lock with a lease + \"do I still hold it?\" before writing", checkBeforeWrite: true, useToken: false);
Run("3. lock with a lease + fencing token checked by the stock table", checkBeforeWrite: false, useToken: true);

static string Clock(int t) => $"6:00:{t:D2}";

static int WarehouseFeed(int now) => now < 10 ? 14 : 3;

static void Run(string title, bool checkBeforeWrite, bool useToken)
{
    Console.WriteLine(title);
    var locks = new LockService();
    var stock = new StockTable();

    int token1 = locks.Acquire("sync-1", 0)!.Value;
    int count1 = WarehouseFeed(0);
    Console.WriteLine($"  {Clock(0)}  sync-1 takes the lock (token {token1}), reads linen throws = {count1}");

    if (checkBeforeWrite)
        Console.WriteLine($"  {Clock(PauseFrom)}  sync-1 checks: still the holder? {(locks.Holds("sync-1", PauseFrom) ? "yes" : "no")}");

    Console.WriteLine($"  {Clock(PauseFrom)}  sync-1's machine is paused for {PauseTo - PauseFrom} s");
    Console.WriteLine($"  {Clock(Lease)}  the lease runs out; nobody tells sync-1");

    int token2 = locks.Acquire("sync-2", 17)!.Value;
    int count2 = WarehouseFeed(17);
    stock.Write(count2, useToken ? token2 : null);
    Console.WriteLine($"  {Clock(17)}  sync-2 takes the lock (token {token2}), reads {count2}, writes {count2}");

    bool accepted = stock.Write(count1, useToken ? token1 : null);
    if (accepted)
        Console.WriteLine($"  {Clock(PauseTo)}  sync-1 wakes up, writes {count1}: accepted   <- an old count over a newer one");
    else
        Console.WriteLine($"  {Clock(PauseTo)}  sync-1 wakes up, writes {count1} with token {token1}: rejected (row has seen {stock.Fence}), sync-1 stops");

    int sold = Math.Min(Demand, stock.Qty);
    int oversold = Math.Max(0, sold - Shelf);
    Console.WriteLine($"  stock table says {stock.Qty}; {Shelf} on the shelf; by 9:30 sold {sold}, told sold out {Demand - sold}, oversold {oversold}\n");
}

static class Settings
{
    public const int Lease = 15;
    public const int PauseFrom = 1, PauseTo = 41;
    public const int Shelf = 3;
    public const int Demand = 9;
}

class LockService
{
    string? holder;
    int expires, nextToken = 41;

    public int? Acquire(string worker, int now)
    {
        if (holder is not null && now < expires) return null;
        holder = worker; expires = now + Settings.Lease;
        return nextToken++;
    }

    public bool Holds(string worker, int now) => holder == worker && now < expires;
}

class StockTable
{
    public int Qty = 14;
    public int Fence;

    public bool Write(int qty, int? token)
    {
        if (token is int t)
        {
            if (t < Fence) return false;
            Fence = t;
        }
        Qty = qty;
        return true;
    }
}
