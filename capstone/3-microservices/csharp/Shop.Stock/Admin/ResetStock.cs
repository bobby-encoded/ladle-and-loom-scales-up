namespace Shop.Stock.Admin;

static class ResetStock
{
    const string Schema = """
        DROP TABLE IF EXISTS reservations, stock;
        CREATE TABLE stock        (sku text PRIMARY KEY, qty int NOT NULL CHECK (qty >= 0));
        CREATE TABLE reservations (order_id int PRIMARY KEY, sku text NOT NULL, status text NOT NULL);
        INSERT INTO stock VALUES ('LL-POUR-SET', 3), ('LL-LINEN-THROW', 1), ('LL-OAK-LADLE', 5);
        """;

    // For the demo only: put the tables back to the start of the day. The service owns its own schema,
    // so it is the service that creates it. A real service would run versioned migrations at deploy time.
    public static void Map(WebApplication app) => app.MapPost("/admin/reset", async (Db db) =>
    {
        await using var connection = await db.Open();
        await Db.Sql(connection, null, Schema).ExecuteNonQueryAsync();
        return Results.Json(new { reset = true });
    });
}
