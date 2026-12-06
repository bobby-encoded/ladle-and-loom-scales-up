using Shop.Platform;

namespace Shop.Payments.Charge;

static class ChargeCard
{
    // A stand-in for the card company, which declines one card number.
    public static async Task<bool> Run(Db db, int orderId, string card, int amountCents)
    {
        if (card == PaymentsApi.DeclinedCard) return false;
        return await db.AsModule("payments", async () =>
        {
            await db.Run("INSERT INTO payments.payments VALUES ($1, $2, 'captured')", orderId, amountCents);
            return true;
        });
    }
}
