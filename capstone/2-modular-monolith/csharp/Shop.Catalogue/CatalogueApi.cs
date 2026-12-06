using Shop.Catalogue.ProductDetails;
using Shop.Platform;

namespace Shop.Catalogue;

// The catalogue module's interface. It is the only public type in this project. Everything in the
// feature folders is `internal`, so another module that tries to use it does not compile.
public static class CatalogueApi
{
    public static Task<(string Name, int PriceCents)> ProductDetails(Db db, string sku) => FindProduct.Run(db, sku);
}
