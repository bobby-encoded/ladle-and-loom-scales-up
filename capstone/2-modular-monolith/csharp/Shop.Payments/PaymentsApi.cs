using Shop.Payments.CapturedTotal;
using Shop.Payments.Charge;
using Shop.Payments.Status;
using Shop.Platform;

namespace Shop.Payments;

// The payments module's interface.
public static class PaymentsApi
{
    public const string DeclinedCard = "4000-0002";

    public static Task<bool> Charge(Db db, int orderId, string card, int amountCents) => ChargeCard.Run(db, orderId, card, amountCents);

    public static Task<string> StatusOf(Db db, int orderId) => PaymentStatus.Run(db, orderId);

    public static Task<(long Count, long TotalCents)> CapturedTotal(Db db) => CapturedPayments.Run(db);
}
