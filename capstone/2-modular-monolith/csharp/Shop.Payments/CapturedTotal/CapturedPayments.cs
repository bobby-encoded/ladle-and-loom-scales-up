using Shop.Platform;

namespace Shop.Payments.CapturedTotal;

static class CapturedPayments
{
    public static Task<(long Count, long TotalCents)> Run(Db db) => db.AsModule("payments", async () =>
    {
        var row = await db.Row("SELECT count(*), COALESCE(sum(amount_cents), 0) FROM payments.payments WHERE status = 'captured'");
        return ((long)row![0], (long)row[1]);
    });
}
