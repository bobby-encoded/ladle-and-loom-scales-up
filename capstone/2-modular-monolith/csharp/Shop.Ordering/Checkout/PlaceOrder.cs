using Shop.Catalogue;
using Shop.Payments;
using Shop.Platform;
using Shop.Stock;

namespace Shop.Ordering.Checkout;

// The checkout slice. Everything this one feature needs lives in this folder: the steps, and its SQL.
//
// That is what "vertical slice" means. The alternative, layers (a Controllers folder, a Services
// folder, a Repositories folder), spreads one feature across three places, so one change touches
// three folders. Here a change to checkout is a change to this folder.
static class PlaceOrder
{
    // Still ONE transaction, across four modules. That is the big advantage of this build over build 3:
    // the modules are separated by rules, and the database can still undo everything together.
    public static async Task<string> Run(Db db, int orderId, string customer, string sku, string card)
    {
        await using var transaction = await db.Connection.BeginTransactionAsync();
        if (!await StockApi.Reserve(db, sku))
        {
            await transaction.RollbackAsync();
            return "sold out, not charged";
        }
        var (_, price) = await CatalogueApi.ProductDetails(db, sku);
        await db.AsModule("ordering", async () =>
        {
            await db.Run("INSERT INTO ordering.orders VALUES ($1, $2, $3, $4, 'confirmed')", orderId, customer, sku, price);
            return true;
        });
        if (!await PaymentsApi.Charge(db, orderId, card, price))
        {
            await transaction.RollbackAsync();
            return "card declined, nothing reserved";
        }
        await transaction.CommitAsync();
        return "confirmed";
    }

    public static Task<long> ConfirmedCount(Db db) => db.AsModule("ordering", async () =>
        (long)(await db.Scalar("SELECT count(*) FROM ordering.orders WHERE status = 'confirmed'"))!);
}
