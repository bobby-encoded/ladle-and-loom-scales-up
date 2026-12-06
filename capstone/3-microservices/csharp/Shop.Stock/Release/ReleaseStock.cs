namespace Shop.Stock.Release;

record ReleaseRequest(int OrderId);

static class ReleaseStock
{
    public static void Map(WebApplication app) => app.MapPost("/release", async (ReleaseRequest request, Db db) =>
    {
        // The undo for reserve. It must be safe to call twice, and safe to call when nothing was
        // reserved, because a saga's recovery may call it without knowing how far things got.
        await using var connection = await db.Open();
        await using var transaction = await connection.BeginTransactionAsync();
        var sku = await Db.Sql(connection, transaction, "UPDATE reservations SET status = 'released' WHERE order_id = $1 AND status = 'held' RETURNING sku", request.OrderId).ExecuteScalarAsync();
        if (sku is not null)
            await Db.Sql(connection, transaction, "UPDATE stock SET qty = qty + 1 WHERE sku = $1", sku).ExecuteNonQueryAsync();
        await transaction.CommitAsync();
        return Results.Json(new { released = sku is not null });
    });
}
