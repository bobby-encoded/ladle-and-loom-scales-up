namespace Shop.Storefront.OrderPage;

static class ShowOrder
{
    // One thing, by its ID: ask the service that owns each piece (API composition, chapter 14). If
    // payments doesn't answer, the page still shows the order.
    public static void Map(WebApplication app) => app.MapGet("/orders/{orderId:int}/page", async (int orderId, Db db, IServices services) =>
    {
        string customer, name, orderStatus;
        int total;
        await using (var connection = await db.Open())
        await using (var reader = await Db.Sql(connection, null,
            "SELECT o.customer, p.name, o.total_cents, o.status FROM orders o JOIN products p USING (sku) WHERE o.order_id = $1", orderId).ExecuteReaderAsync())
        {
            await reader.ReadAsync();
            (customer, name, total, orderStatus) = (reader.GetString(0), reader.GetString(1), reader.GetInt32(2), reader.GetString(3));
        }
        var (status, payload) = await services.Payments($"/status/{orderId}");
        var payment = status == 200 ? payload!.Value.GetProperty("status").GetString() : "status unavailable right now";
        return Results.Json(new { page = $"order {orderId}: {customer}, {name}, {Money.Format(total)}, order {orderStatus}, payment {payment}" });
    });
}
