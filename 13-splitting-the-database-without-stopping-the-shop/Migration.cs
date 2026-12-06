using static Move;

var day = TheDay();
var drops = NetworkDrops();
var writeOffs = day.Count(w => w.Kind == "write_off");
Console.WriteLine($"Ladle & Loom stock table: {Skus.Length} SKUs, {Writes} writes, the move starts at write {MoveStarts}");
Console.WriteLine("The new stock service has a bug nobody knows about: it adds write-offs instead of subtracting them"
    + $" ({writeOffs} that day)\n");
BigBang(day);
DualWrite(day, drops);
ParallelRunThenFlip(day, drops);

record Write(int Tick, string Sku, string Kind, int Units);

static class Move
{
    public static readonly string[] Skus =
        ["LL-POUR-SET", "LL-LINEN-THROW", "LL-OAK-LADLE", "LL-TEA-TOWELS", "LL-MUG-PAIR", "LL-LINEN-DUVET-Q"];
    public const int OpeningQty = 500;
    public const int Writes = 1200;
    public const int MoveStarts = 300;
    public const int CopyTakes = 40;
    public const int SwitchAt = 900;
    public const int CompareEvery = 20;
    public const int FixTakes = 60;
    public const int FlipPause = 2;
    public const ulong Seed = 1307;
    public const ulong NetworkSeed = 4471;
    public const ulong NetworkFailsPer100 = 2;

    static IEnumerable<ulong> Lcg(ulong seed)
    {
        var x = seed;
        while (true)
        {
            unchecked { x = x * 6364136223846793005UL + 1442695040888963407UL; }
            yield return x >> 33;
        }
    }

    public static List<Write> TheDay()
    {
        using var numbers = Lcg(Seed).GetEnumerator();
        ulong Next() { numbers.MoveNext(); return numbers.Current; }
        var writes = new List<Write>();
        for (var tick = 0; tick < Writes; tick++)
        {
            var sku = Skus[Next() % (ulong)Skus.Length];
            var roll = Next() % 100;
            var size = Next();
            if (roll < 80) writes.Add(new Write(tick, sku, "reserve", 1));
            else if (roll < 95) writes.Add(new Write(tick, sku, "restock", 5 + (int)(size % 20)));
            else writes.Add(new Write(tick, sku, "write_off", 1 + (int)(size % 3)));
        }
        return writes;
    }

    public static List<bool> NetworkDrops() =>
        Lcg(NetworkSeed).Take(Writes).Select(n => n % 100 < NetworkFailsPer100).ToList();

    static Dictionary<string, int> OpeningStock() => Skus.ToDictionary(sku => sku, _ => OpeningQty);

    static void OldCode(Dictionary<string, int> stock, Write write) =>
        stock[write.Sku] += write.Kind == "restock" ? write.Units : -write.Units;

    static void NewServiceV1(Dictionary<string, int> stock, Write write) =>
        stock[write.Sku] += write.Kind == "reserve" ? -write.Units : write.Units;

    static readonly Action<Dictionary<string, int>, Write> NewServiceV2 = OldCode;

    static List<string> WrongSkus(Dictionary<string, int> stock, Dictionary<string, int> truth) =>
        Skus.Where(sku => stock[sku] != truth[sku]).ToList();

    static int UnitsOff(Dictionary<string, int> stock, Dictionary<string, int> truth) =>
        Skus.Sum(sku => Math.Abs(stock[sku] - truth[sku]));

    public static void BigBang(List<Write> writes)
    {
        var old = OpeningStock();
        var truth = OpeningStock();
        Dictionary<string, int>? fresh = null;
        int refused = 0, onlyInNew = 0;
        foreach (var write in writes.Take(SwitchAt))
        {
            if (write.Tick < MoveStarts)
            {
                OldCode(old, write);
                OldCode(truth, write);
            }
            else if (write.Tick < MoveStarts + CopyTakes)
            {
                refused++;
            }
            else
            {
                fresh ??= new Dictionary<string, int>(old);
                NewServiceV1(fresh, write);
                OldCode(truth, write);
                onlyInNew++;
            }
        }
        Console.WriteLine("1. big bang: close the shop, copy the table, open on the new service");
        Console.WriteLine($"  writes refused while the shop was closed        {refused,4}");
        Console.WriteLine($"  mismatches found before customers were on it    {0,4}");
        Console.WriteLine($"  SKUs with a wrong count when someone noticed    {WrongSkus(fresh!, truth).Count,4}   ({UnitsOff(fresh!, truth)} units off)");
        Console.WriteLine($"  writes a rollback would lose                    {onlyInNew,4}\n");
    }

    public static void DualWrite(List<Write> writes, List<bool> drops)
    {
        var old = OpeningStock();
        Dictionary<string, int>? fresh = null;
        var dropped = 0;
        foreach (var write in writes.Take(SwitchAt))
        {
            OldCode(old, write);
            if (write.Tick < MoveStarts) continue;
            fresh ??= new Dictionary<string, int>(old);
            if (drops[write.Tick]) dropped++;
            else NewServiceV1(fresh, write);
        }
        Console.WriteLine("2. dual write: the app writes to the old table, then to the new service");
        Console.WriteLine($"  writes refused while the shop was closed        {0,4}");
        Console.WriteLine($"  second writes that never arrived                {dropped,4}");
        Console.WriteLine($"  mismatches found before customers were on it    {0,4}   (nobody compared)");
        Console.WriteLine($"  SKUs with a wrong count at the switch           {WrongSkus(fresh!, old).Count,4}   ({UnitsOff(fresh!, old)} units off)");
        Console.WriteLine($"  writes a rollback would lose                    {0,4}   (until the old table stops being written)\n");
    }

    public static void ParallelRunThenFlip(List<Write> writes, List<bool> drops)
    {
        var old = OpeningStock();
        Dictionary<string, int>? fresh = null;
        Action<Dictionary<string, int>, Write> service = NewServiceV1;
        int? fixDue = null;
        var foundAt = new List<int>();
        int retried = 0, delayed = 0;
        foreach (var write in writes)
        {
            if (write.Tick == MoveStarts) fresh = new Dictionary<string, int>(old);
            if (fixDue == write.Tick)
            {
                service = NewServiceV2;
                fresh = new Dictionary<string, int>(old);
            }
            if (write.Tick >= SwitchAt && write.Tick < SwitchAt + FlipPause) delayed++;
            OldCode(old, write);
            if (fresh is null) continue;
            if (drops[write.Tick]) retried++;
            service(fresh, write);
            if (write.Tick < SwitchAt && write.Tick % CompareEvery == 0 && WrongSkus(fresh, old).Count > 0)
            {
                foundAt.Add(write.Tick);
                fixDue ??= write.Tick + FixTakes;
            }
        }
        var cleanFor = SwitchAt - 1 - foundAt[^1];
        Console.WriteLine("3. parallel run: the new service replays every write from a log; compare, fix, then flip");
        Console.WriteLine($"  writes refused while the shop was closed        {0,4}");
        Console.WriteLine($"  writes the replay had to retry                  {retried,4}   (all applied, in order)");
        Console.WriteLine($"  mismatches found before customers were on it    {foundAt.Count,4}   (first at write {foundAt[0]},"
            + $" fixed by write {foundAt[0] + FixTakes})");
        Console.WriteLine($"  clean compares in a row before the flip         {cleanFor / CompareEvery,4}");
        Console.WriteLine($"  writes held during the flip, then applied       {delayed,4}");
        Console.WriteLine($"  SKUs with a wrong count at the end              {WrongSkus(fresh!, old).Count,4}");
        Console.WriteLine($"  writes a rollback would lose                    {0,4}   (the old table is kept in step for a week)");
    }
}
