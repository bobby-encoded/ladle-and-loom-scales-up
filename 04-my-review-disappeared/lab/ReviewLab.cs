#:package Npgsql@11.0.0

using Npgsql;

const string Leader = "Host=localhost;Port=55433;Username=loom;Password=local-lab-only;Database=shop";
const string Replica = "Host=localhost;Port=55434;Username=loom;Password=local-lab-only;Database=shop";
string Seen(int reviewId) => $"SELECT count(*) FROM reviews WHERE review_id = {reviewId}";

await using var leader = new NpgsqlConnection(Leader);
await using var replica = new NpgsqlConnection(Replica);
await leader.OpenAsync();
await replica.OpenAsync();

Console.WriteLine("THE ISSUE: every reload reads from the replica");
var (reviewId, _) = await PostReview();
for (int second = 1; second <= 6; second++)
{
    await Task.Delay(1000);
    bool seen = await Scalar<long>(replica, Seen(reviewId)) > 0;
    Console.WriteLine($"  reload at {second} s: {(seen ? "seen" : "missing")}");
}

Console.WriteLine("\nTHE FIX: read your own writes, by log position");
(reviewId, var writtenAt) = await PostReview();
for (int second = 1; second <= 6; second++)
{
    await Task.Delay(1000);
    bool caughtUp = await Scalar<bool>(replica, $"SELECT pg_last_wal_replay_lsn() >= '{writtenAt}'::pg_lsn");
    var source = caughtUp ? replica : leader;
    bool seen = await Scalar<long>(source, Seen(reviewId)) > 0;
    Console.WriteLine($"  reload at {second} s: {(seen ? "seen" : "missing")} (from the {(caughtUp ? "replica" : "leader")})");
}

async Task<(int reviewId, string lsn)> PostReview()
{
    int id = await Scalar<int>(leader, "INSERT INTO reviews (customer, sku, body) VALUES ('maya', 'LL-POUR-SET', " +
                                       "'Arrived cracked, but support sent a new one in two days. Lovely pour.') RETURNING review_id");
    return (id, await Scalar<string>(leader, "SELECT pg_current_wal_lsn()::text"));
}

static async Task<T> Scalar<T>(NpgsqlConnection conn, string sql)
{
    await using var cmd = new NpgsqlCommand(sql, conn);
    return (T)(await cmd.ExecuteScalarAsync())!;
}
