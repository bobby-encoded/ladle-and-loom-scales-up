#:package Npgsql@11.0.0

using Npgsql;

const string Db = "Host=localhost;Port=55607;Username=loom;Password=local-lab-only;Database=shop";
const int Start = 40, Delivery = 30, WriteOff = -12, Expected = Start + Delivery + WriteOff;
const string Sku = "sku = 'LL-LINEN-THROW'";

using var admin = new NpgsqlConnection(Db);
using var owner = new NpgsqlConnection(Db);
using var support = new NpgsqlConnection(Db);
admin.Open(); owner.Open(); support.Open();

Console.WriteLine($"LL-LINEN-THROW: {Start} in stock; the owner adds {Delivery}, support writes off {-WriteOff}.\n");
foreach (var scenario in new Action[] { ReadModifyWrite, AtomicUpdate, SelectForUpdate, VersionColumn, RepeatableRead })
{
    Reset();
    scenario();
}

int Exec(NpgsqlConnection conn, string sql)
{
    using var cmd = new NpgsqlCommand(sql, conn);
    return cmd.ExecuteNonQuery();
}

int Qty(NpgsqlConnection conn, string suffix = "")
{
    using var cmd = new NpgsqlCommand($"SELECT qty FROM stock WHERE {Sku}{suffix}", conn);
    return (int)cmd.ExecuteScalar()!;
}

(int qty, int version) ReadWithVersion(NpgsqlConnection conn)
{
    using var cmd = new NpgsqlCommand($"SELECT qty, version FROM stock WHERE {Sku}", conn);
    using var r = cmd.ExecuteReader();
    r.Read();
    return (r.GetInt32(0), r.GetInt32(1));
}

void Reset()
{
    Exec(admin, "DROP TABLE IF EXISTS stock");
    Exec(admin, "CREATE TABLE stock (sku text PRIMARY KEY, qty int NOT NULL, version int NOT NULL)");
    Exec(admin, $"INSERT INTO stock VALUES ('LL-LINEN-THROW', {Start}, 7)");
}

void Finish()
{
    int final = Qty(admin);
    Console.WriteLine($"  final: {final}   expected: {Expected}   {(final == Expected ? "ok" : "LOST UPDATE")}\n");
}

Task WaitBehindLock(Action work)
{
    var task = Task.Run(work);
    bool finished = task.Wait(TimeSpan.FromSeconds(1));
    Console.WriteLine($"  support  ... still waiting after 1 s: {(!finished ? "True" : "False")}");
    return task;
}

void ReadModifyWrite()
{
    Console.WriteLine("1. read, change in the app, write back (BEGIN ... COMMIT, READ COMMITTED)");
    Exec(owner, "BEGIN"); Exec(support, "BEGIN");
    int ownerSaw = Qty(owner), supportSaw = Qty(support);
    Console.WriteLine($"  owner    SELECT qty -> {ownerSaw}\n  support  SELECT qty -> {supportSaw}");
    Exec(support, $"UPDATE stock SET qty = {supportSaw + WriteOff} WHERE {Sku}");
    Exec(support, "COMMIT"); Console.WriteLine($"  support  UPDATE SET qty = {supportSaw + WriteOff}; COMMIT");
    Exec(owner, $"UPDATE stock SET qty = {ownerSaw + Delivery} WHERE {Sku}");
    Exec(owner, "COMMIT"); Console.WriteLine($"  owner    UPDATE SET qty = {ownerSaw + Delivery}; COMMIT");
    Finish();
}

void AtomicUpdate()
{
    Console.WriteLine("2. atomic update: SET qty = qty + delta");
    Exec(owner, "BEGIN");
    Exec(owner, $"UPDATE stock SET qty = qty + {Delivery} WHERE {Sku}");
    Console.WriteLine($"  owner    UPDATE SET qty = qty + {Delivery} (not committed yet)");
    Console.WriteLine($"  support  UPDATE SET qty = qty - {-WriteOff}");
    var task = WaitBehindLock(() => Exec(support, $"UPDATE stock SET qty = qty + ({WriteOff}) WHERE {Sku}"));
    Exec(owner, "COMMIT"); Console.WriteLine("  owner    COMMIT");
    task.Wait(); Console.WriteLine("  support  (lock granted) runs on the new value; COMMIT");
    Finish();
}

void SelectForUpdate()
{
    Console.WriteLine("3. SELECT ... FOR UPDATE");
    Exec(owner, "BEGIN"); Exec(support, "BEGIN");
    int ownerSaw = Qty(owner, " FOR UPDATE");
    Console.WriteLine($"  owner    SELECT qty FOR UPDATE -> {ownerSaw}");
    int supportSaw = 0;
    Console.WriteLine("  support  SELECT qty FOR UPDATE");
    var task = WaitBehindLock(() => supportSaw = Qty(support, " FOR UPDATE"));
    Exec(owner, $"UPDATE stock SET qty = {ownerSaw + Delivery} WHERE {Sku}");
    Exec(owner, "COMMIT"); Console.WriteLine($"  owner    UPDATE SET qty = {ownerSaw + Delivery}; COMMIT");
    task.Wait(); Console.WriteLine($"  support  (lock granted) -> {supportSaw}");
    Exec(support, $"UPDATE stock SET qty = {supportSaw + WriteOff} WHERE {Sku}");
    Exec(support, "COMMIT"); Console.WriteLine($"  support  UPDATE SET qty = {supportSaw + WriteOff}; COMMIT");
    Finish();
}

void VersionColumn()
{
    Console.WriteLine("4. version column (no locks held between read and write)");
    int Write(NpgsqlConnection conn, int qty, int version) =>
        Exec(conn, $"UPDATE stock SET qty = {qty}, version = version + 1 WHERE {Sku} AND version = {version}");
    var (oQty, oVer) = ReadWithVersion(owner);
    var (sQty, sVer) = ReadWithVersion(support);
    Console.WriteLine($"  owner    read {oQty}, v{oVer}\n  support  read {sQty}, v{sVer}");
    int rows = Write(support, sQty + WriteOff, sVer);
    Console.WriteLine($"  support  UPDATE qty = {sQty + WriteOff} WHERE version = {sVer} -> {rows} row");
    rows = Write(owner, oQty + Delivery, oVer);
    Console.WriteLine($"  owner    UPDATE qty = {oQty + Delivery} WHERE version = {oVer} -> {rows} rows");
    while (rows == 0)
    {
        (oQty, oVer) = ReadWithVersion(owner);
        rows = Write(owner, oQty + Delivery, oVer);
        Console.WriteLine($"  owner    read again {oQty}, v{oVer}; UPDATE qty = {oQty + Delivery} WHERE version = {oVer} -> {rows} row");
    }
    Finish();
}

void RepeatableRead()
{
    Console.WriteLine("5. REPEATABLE READ: Postgres refuses the stale write");
    Exec(owner, "BEGIN ISOLATION LEVEL REPEATABLE READ"); Exec(support, "BEGIN ISOLATION LEVEL REPEATABLE READ");
    int ownerSaw = Qty(owner), supportSaw = Qty(support);
    Console.WriteLine($"  owner    SELECT qty -> {ownerSaw}\n  support  SELECT qty -> {supportSaw}");
    Exec(support, $"UPDATE stock SET qty = {supportSaw + WriteOff} WHERE {Sku}");
    Exec(support, "COMMIT"); Console.WriteLine($"  support  UPDATE SET qty = {supportSaw + WriteOff}; COMMIT");
    try
    {
        Exec(owner, $"UPDATE stock SET qty = {ownerSaw + Delivery} WHERE {Sku}");
    }
    catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.SerializationFailure)
    {
        Exec(owner, "ROLLBACK");
        Console.WriteLine($"  owner    UPDATE SET qty = {ownerSaw + Delivery} -> {e.SqlState}: {e.MessageText}");
        Exec(owner, "BEGIN ISOLATION LEVEL REPEATABLE READ");
        ownerSaw = Qty(owner);
        Exec(owner, $"UPDATE stock SET qty = {ownerSaw + Delivery} WHERE {Sku}");
        Console.WriteLine($"  owner    retry: SELECT qty -> {ownerSaw}; UPDATE SET qty = {ownerSaw + Delivery}");
    }
    Exec(owner, "COMMIT"); Console.WriteLine("  owner    COMMIT");
    Finish();
}
