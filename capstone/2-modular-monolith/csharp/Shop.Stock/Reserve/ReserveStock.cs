using Shop.Platform;

namespace Shop.Stock.Reserve;

static class ReserveStock
{
    // One statement reads and writes the count, and refuses to go below zero (chapter 7).
    public static Task<bool> Run(Db db, string sku, string region) => db.AsModule("stock", async () =>
    {
        var taken = await StockStorage.IsPerRegion(db)
            ? await db.Scalar("UPDATE stock.stock SET qty = qty - 1 WHERE sku = $1 AND region = $2 AND qty >= 1 RETURNING sku", sku, region)
            : await db.Scalar("UPDATE stock.stock SET qty = qty - 1 WHERE sku = $1 AND qty >= 1 RETURNING sku", sku);
        return taken is not null;
    });
}
