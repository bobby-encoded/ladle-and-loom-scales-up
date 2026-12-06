using Shop.Catalogue;
using Shop.Payments;
using Shop.Platform;

namespace Shop.Ordering.OrderPage;

static class ShowOrder
{
    // No JOIN across modules any more. Three calls, stitched together here. They are ordinary
    // in-process calls, so this costs almost nothing. In build 3 the same three become network calls.
    public static async Task<string> Run(Db db, int orderId)
    {
        var order = await db.AsModule("ordering", () =>
            db.Row("SELECT customer, sku, total_cents, status FROM ordering.orders WHERE order_id = $1", orderId));
        var (name, _) = await CatalogueApi.ProductDetails(db, (string)order![1]);
        return $"order {orderId}: {order[0]}, {name}, {Db.Money((int)order[2])}, order {order[3]},"
            + $" payment {await PaymentsApi.StatusOf(db, orderId)}";
    }
}
