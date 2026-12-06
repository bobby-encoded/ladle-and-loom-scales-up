namespace Shop.Stock.Reserve;

record ReserveRequest(int OrderId, string Sku);

static class ReserveStock
{
    public static void Map(WebApplication app) => app.MapPost("/reserve", async (ReserveRequest request, Db db) =>
    {
        // The order ID is the idempotency key. If the storefront didn't hear our answer and asks again,
        // the second request finds the reservation already made and takes nothing more (chapter 16).
        // Other scenario: without this, a retried reserve takes two throws for one order.
        await using var connection = await db.Open();
        await using var transaction = await connection.BeginTransactionAsync();
        var existing = await Db.Sql(connection, transaction, "SELECT 1 FROM reservations WHERE order_id = $1", request.OrderId).ExecuteScalarAsync();
        if (existing is not null) return Results.Json(new { reserved = true });
        var taken = await Db.Sql(connection, transaction, "UPDATE stock SET qty = qty - 1 WHERE sku = $1 AND qty >= 1 RETURNING sku", request.Sku).ExecuteScalarAsync();
        if (taken is null) return Results.Json(new { reserved = false }, statusCode: 409);
        await Db.Sql(connection, transaction, "INSERT INTO reservations VALUES ($1, $2, 'held')", request.OrderId, request.Sku).ExecuteNonQueryAsync();
        await transaction.CommitAsync();
        return Results.Json(new { reserved = true });
    });
}
