using System.Globalization;
using static Settings;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

Console.WriteLine($"LL-LINEN-THROW: {Start} in stock. The owner adds {Delivery} (a delivery); support writes off {-WriteOff} (damaged).");
Console.WriteLine($"Done one after the other, the answer is {Expected}.\n");
ReadModifyWrite();
AtomicUpdate();
SelectForUpdate();
VersionColumn();
RepeatableRead();

static string Sums(int baseQty, int delta) => $"{baseQty} {(delta > 0 ? "+" : "-")} {Math.Abs(delta)}";

static void Log(string who, string what) => Console.WriteLine($"  {who,-8} {what}");

static void Finish(Stock row, string noteIfWrong)
{
    if (row.Qty == Expected) Console.WriteLine($"  final: {row.Qty}   expected: {Expected}   ok\n");
    else Console.WriteLine($"  final: {row.Qty}   expected: {Expected}   LOST UPDATE: {noteIfWrong}\n");
}

static void ReadModifyWrite()
{
    Console.WriteLine("1. read, change in the app, write back (inside BEGIN ... COMMIT, READ COMMITTED)");
    var row = new Stock();
    int ownerSaw = row.Qty;   Log("owner", $"SELECT qty              -> {ownerSaw}");
    int supportSaw = row.Qty; Log("support", $"SELECT qty              -> {supportSaw}");
    row.Qty = supportSaw + WriteOff; Log("support", $"UPDATE SET qty = {row.Qty}     ({Sums(supportSaw, WriteOff)})   COMMIT");
    row.Qty = ownerSaw + Delivery;   Log("owner", $"UPDATE SET qty = {row.Qty}     ({Sums(ownerSaw, Delivery)})   COMMIT");
    Finish(row, $"the write-off vanished; {row.Qty - Expected} throws that don't exist are for sale");
}

static void AtomicUpdate()
{
    Console.WriteLine("2. atomic update: let the database do the arithmetic");
    var row = new Stock();
    row.LockedBy = "owner"; row.Qty += Delivery;
    Log("owner", $"UPDATE SET qty = qty + 30  -> {row.Qty}   (row locked)");
    row.Waiting.Enqueue("support"); Log("support", "UPDATE SET qty = qty - 12  ... waits for the row lock");
    row.LockedBy = null; Log("owner", "COMMIT");
    row.LockedBy = row.Waiting.Dequeue(); row.Qty += WriteOff;
    Log("support", $"(lock granted) qty = {Sums(row.Qty - WriteOff, WriteOff)} -> {row.Qty}   COMMIT");
    row.LockedBy = null;
    Finish(row, "");
}

static void SelectForUpdate()
{
    Console.WriteLine("3. SELECT ... FOR UPDATE: lock the row while you decide");
    var row = new Stock();
    row.LockedBy = "owner"; int ownerSaw = row.Qty;
    Log("owner", $"SELECT qty FOR UPDATE   -> {ownerSaw}   (row locked)");
    row.Waiting.Enqueue("support"); Log("support", "SELECT qty FOR UPDATE   ... waits for the row lock");
    row.Qty = ownerSaw + Delivery; Log("owner", $"UPDATE SET qty = {row.Qty}     ({Sums(ownerSaw, Delivery)})   COMMIT");
    row.LockedBy = null;
    row.LockedBy = row.Waiting.Dequeue(); int supportSaw = row.Qty;
    Log("support", $"(lock granted)          -> {supportSaw}");
    row.Qty = supportSaw + WriteOff; Log("support", $"UPDATE SET qty = {row.Qty}     ({Sums(supportSaw, WriteOff)})   COMMIT");
    row.LockedBy = null;
    Finish(row, "");
}

static void VersionColumn()
{
    Console.WriteLine("4. version column: write only if nobody changed the row since you read it");
    var row = new Stock();

    bool UpdateIfUnchanged(string who, int readQty, int delta, int readVersion)
    {
        int newQty = readQty + delta;
        string sumText = Sums(readQty, delta);
        if (row.Version == readVersion)
        {
            row.Qty = newQty; row.Version++;
            Log(who, $"UPDATE qty = {newQty} WHERE version = {readVersion}   ({sumText})  -> 1 row, now version {row.Version}");
            return true;
        }
        Log(who, $"UPDATE qty = {newQty} WHERE version = {readVersion}   ({sumText})  -> 0 rows: changed, read again");
        return false;
    }

    int ownerQty = row.Qty, ownerVersion = row.Version;
    Log("owner", $"SELECT qty, version     -> {ownerQty}, v{ownerVersion}");
    int supportQty = row.Qty, supportVersion = row.Version;
    Log("support", $"SELECT qty, version     -> {supportQty}, v{supportVersion}");
    UpdateIfUnchanged("support", supportQty, WriteOff, supportVersion);
    if (!UpdateIfUnchanged("owner", ownerQty, Delivery, ownerVersion))
    {
        ownerQty = row.Qty; ownerVersion = row.Version;
        Log("owner", $"SELECT qty, version     -> {ownerQty}, v{ownerVersion}");
        UpdateIfUnchanged("owner", ownerQty, Delivery, ownerVersion);
    }
    Finish(row, "");
}

static void RepeatableRead()
{
    Console.WriteLine("5. Postgres REPEATABLE READ: the stale write is refused, and the app retries");
    var row = new Stock();
    int ownerQty = row.Qty, ownerSnapshot = row.Version;
    Log("owner", $"BEGIN ISOLATION LEVEL REPEATABLE READ; SELECT qty -> {ownerQty}");
    int supportQty = row.Qty;
    Log("support", $"BEGIN ISOLATION LEVEL REPEATABLE READ; SELECT qty -> {supportQty}");
    row.Qty = supportQty + WriteOff; row.Version++;
    Log("support", $"UPDATE SET qty = {row.Qty}     ({Sums(supportQty, WriteOff)})   COMMIT");
    if (row.Version != ownerSnapshot)
    {
        Log("owner", $"UPDATE SET qty = {ownerQty + Delivery}     -> ERROR 40001, could not serialize; ROLLBACK");
        ownerQty = row.Qty;
        Log("owner", $"retry: BEGIN ...; SELECT qty -> {ownerQty}");
    }
    row.Qty = ownerQty + Delivery; row.Version++;
    Log("owner", $"UPDATE SET qty = {row.Qty}     ({Sums(ownerQty, Delivery)})   COMMIT");
    Finish(row, "");
}

class Stock
{
    public int Qty = Start, Version = 7;
    public string? LockedBy;
    public Queue<string> Waiting = new();
}

static class Settings
{
    public const int Start = 40, Delivery = +30, WriteOff = -12;
    public const int Expected = Start + Delivery + WriteOff;
}
