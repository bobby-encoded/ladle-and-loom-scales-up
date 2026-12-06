using Shop.Platform;

namespace Shop.Stock;

// Private to the stock module: how the table is laid out today.
static class StockStorage
{
    public static async Task<bool> IsPerRegion(Db db) => await db.Scalar(
        "SELECT 1 FROM information_schema.columns WHERE table_schema = 'stock' AND table_name = 'stock' AND column_name = 'region'") is not null;
}
