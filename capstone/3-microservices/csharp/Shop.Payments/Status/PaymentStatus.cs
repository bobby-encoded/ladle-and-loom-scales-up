namespace Shop.Payments.Status;

static class PaymentStatus
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/status/{orderId:int}", async (int orderId, Db db) =>
        {
            await using var connection = await db.Open();
            var status = (string?)await Db.Sql(connection, null, "SELECT status FROM payments WHERE order_id = $1", orderId).ExecuteScalarAsync();
            return Results.Json(new { status = status ?? "none" });
        });

        app.MapGet("/count/{orderId:int}", async (int orderId, Db db) =>
        {
            await using var connection = await db.Open();
            var count = (long)(await Db.Sql(connection, null, "SELECT count(*) FROM payments WHERE order_id = $1", orderId).ExecuteScalarAsync())!;
            return Results.Json(new { count });
        });
    }
}
