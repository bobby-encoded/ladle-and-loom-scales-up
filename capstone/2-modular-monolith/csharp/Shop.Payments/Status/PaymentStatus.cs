using Shop.Platform;

namespace Shop.Payments.Status;

static class PaymentStatus
{
    public static Task<string> Run(Db db, int orderId) => db.AsModule("payments", async () =>
        (string?)await db.Scalar("SELECT status FROM payments.payments WHERE order_id = $1", orderId) ?? "none");
}
