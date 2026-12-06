using Shop.Platform;

namespace Shop.Stock.CountPerRegion;

static class SplitByRegion
{
    // The change that broke checkout in chapter 12: stock is counted per region. Here it is a change
    // to one table and to files inside Shop.Stock, and no other module can tell it happened.
    public static Task Run(Db db) => db.AsModule("stock", async () =>
    {
        await db.Run("""
            ALTER TABLE stock.stock ADD COLUMN region text NOT NULL DEFAULT 'na';
            ALTER TABLE stock.stock DROP CONSTRAINT stock_pkey;
            ALTER TABLE stock.stock ADD PRIMARY KEY (sku, region);
            INSERT INTO stock.stock SELECT sku, 0, 'eu' FROM stock.stock WHERE region = 'na';
            """);
        return true;
    });
}
