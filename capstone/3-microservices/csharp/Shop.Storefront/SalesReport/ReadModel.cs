using Npgsql;

namespace Shop.Storefront.SalesReport;

record PaymentEvent(int EventId, int OrderId, string Status, int AmountCents, int Version);

// The sales report's read model (chapter 14): this service's own copy of what was paid.
static class ReadModel
{
    // The version check makes this safe to repeat and safe against events arriving out of order: an
    // older event never replaces a newer one.
    public static async Task Apply(NpgsqlConnection db, IEnumerable<PaymentEvent> events)
    {
        foreach (var e in events)
        {
            await using var transaction = await db.BeginTransactionAsync();
            await Db.Sql(db, transaction, """
                INSERT INTO sales_report VALUES ($1, $2, $3, $4)
                ON CONFLICT (order_id) DO UPDATE SET status = EXCLUDED.status, amount_cents = EXCLUDED.amount_cents,
                    version = EXCLUDED.version WHERE sales_report.version < EXCLUDED.version
                """, e.OrderId, e.Status, e.AmountCents, e.Version).ExecuteNonQueryAsync();
            await Db.Sql(db, transaction, "UPDATE relay_position SET last_event_id = GREATEST(last_event_id, $1) WHERE source = 'payments'", e.EventId).ExecuteNonQueryAsync();
            await transaction.CommitAsync();
        }
    }

    public static async Task<int> Position(NpgsqlConnection db) =>
        (int)(await Db.Sql(db, null, "SELECT last_event_id FROM relay_position WHERE source = 'payments'").ExecuteScalarAsync())!;

    public static async Task<(long Count, long TotalCents)> Totals(NpgsqlConnection db)
    {
        await using var reader = await Db.Sql(db, null,
            "SELECT count(*), COALESCE(sum(amount_cents), 0) FROM sales_report WHERE status = 'captured'").ExecuteReaderAsync();
        await reader.ReadAsync();
        return (reader.GetInt64(0), reader.GetInt64(1));
    }
}
