namespace Shop.Stock.Levels;

static class StockLevels
{
    public static void Map(WebApplication app) => app.MapGet("/levels", async (Db db) =>
    {
        await using var connection = await db.Open();
        var levels = new List<string>();
        await using var reader = await Db.Sql(connection, null, "SELECT sku, qty FROM stock ORDER BY sku").ExecuteReaderAsync();
        while (await reader.ReadAsync()) levels.Add($"{reader.GetString(0)} {reader.GetInt32(1)}");
        return Results.Json(new { levels = string.Join(", ", levels) });
    });
}
