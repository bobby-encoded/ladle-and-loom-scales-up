using Shop.Platform;

namespace Shop.Catalogue.ProductDetails;

static class FindProduct
{
    public static Task<(string Name, int PriceCents)> Run(Db db, string sku) => db.AsModule("catalogue", async () =>
    {
        var row = await db.Row("SELECT name, price_cents FROM catalogue.products WHERE sku = $1", sku);
        return ((string)row![0], (int)row[1]);
    });
}
