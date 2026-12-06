using Shop.Ordering.Checkout;
using Shop.Ordering.OldCartCheck;
using Shop.Ordering.OrderPage;
using Shop.Platform;

namespace Shop.Ordering;

// The ordering module's interface.
public static class OrderingApi
{
    public static Task<string> Checkout(Db db, int orderId, string customer, string sku, string card) =>
        PlaceOrder.Run(db, orderId, customer, sku, card);

    public static Task<long> ConfirmedCount(Db db) => PlaceOrder.ConfirmedCount(db);

    public static Task<string> OrderPage(Db db, int orderId) => ShowOrder.Run(db, orderId);

    public static Task<string> CartCheckTheOldWay(Db db, string sku) => ReadStockDirectly.Run(db, sku);
}
