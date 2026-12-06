namespace Shop.Storefront.Checkout;

record CheckoutRequest(int OrderId, string Customer, string Sku, string Card);

static class PlaceOrder
{
    public static void Map(WebApplication app)
    {
        app.MapPost("/checkout", async (CheckoutRequest request, Db db, IServices services) =>
        {
            await using var connection = await db.Open();
            var result = await Saga.Run(connection, services, request.OrderId, request.Customer, request.Sku, request.Card);
            return Results.Json(new { result, network_calls = services.Calls });
        });

        app.MapGet("/orders/confirmed", async (Db db) =>
        {
            await using var connection = await db.Open();
            var count = (long)(await Db.Sql(connection, null, "SELECT count(*) FROM orders WHERE status = 'confirmed'").ExecuteScalarAsync())!;
            return Results.Json(new { count });
        });
    }
}
