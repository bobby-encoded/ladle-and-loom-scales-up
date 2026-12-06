using Shop.Storefront.PaymentEvents;

namespace Shop.Storefront.SalesReport;

static class WeeklySales
{
    public static void Map(WebApplication app)
    {
        // How far the read model has got, and how many messages this service has had to set aside.
        app.MapGet("/read-model", async (Db db, Consumer consumer) =>
        {
            await using var connection = await db.Open();
            var position = await ReadModel.Position(connection);
            return Results.Json(new { position, dead_lettered = consumer.Address is null ? 0 : await consumer.DeadLetterCount() });
        });

        // A question across many rows: answered from the read model, with no calls to anyone. It works
        // while payments is down, and it is only as fresh as the last event the consumer applied.
        app.MapGet("/reports/sales", async (Db db) =>
        {
            await using var connection = await db.Open();
            var (count, total) = await ReadModel.Totals(connection);
            return Results.Json(new { report = $"{count} orders paid, {Money.Format(total)}" });
        });
    }
}
