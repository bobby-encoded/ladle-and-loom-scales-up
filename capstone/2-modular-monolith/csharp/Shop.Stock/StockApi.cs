using Shop.Platform;
using Shop.Stock.CountPerRegion;
using Shop.Stock.Levels;
using Shop.Stock.Reserve;

namespace Shop.Stock;

// The stock module's interface: questions in the caller's words. "Can I have one?" and "what's left?".
// How the answer is stored is the stock module's own business, which is what lets CountPerRegion change
// the table without any other module noticing.
public static class StockApi
{
    public static Task<bool> Reserve(Db db, string sku, string region = "na") => ReserveStock.Run(db, sku, region);

    public static Task<string> Levels(Db db) => StockLevels.Run(db);

    public static Task CountPerRegion(Db db) => SplitByRegion.Run(db);
}
