using Shop.Platform;

namespace Shop.Stock.Levels;

static class StockLevels
{
    public static Task<string> Run(Db db) => db.AsModule("stock", async () =>
    {
        var rows = await db.Rows("SELECT sku, sum(qty) FROM stock.stock GROUP BY sku ORDER BY sku");
        return string.Join(", ", rows.Select(row => $"{row[0]} {row[1]}"));
    });
}
