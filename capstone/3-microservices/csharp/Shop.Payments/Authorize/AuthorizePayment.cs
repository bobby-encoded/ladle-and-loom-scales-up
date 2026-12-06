namespace Shop.Payments.Authorize;

record AuthorizeRequest(string Key, int OrderId, string Card, int AmountCents);

static class AuthorizePayment
{
    const string DeclinedCard = "4000-0002";

    public static void Map(WebApplication app) => app.MapPost("/authorize", async (AuthorizeRequest request, Db db) =>
    {
        // An authorization is a hold on the card, not a charge. It can be dropped without the customer
        // ever seeing anything on a statement, which is why the saga takes it before confirming the
        // order and only captures (takes the money) at the very end.
        if (request.Card == DeclinedCard) return Results.Json(new { authorized = false }, statusCode: 402);
        // The unique key makes a repeat harmless: the second insert changes nothing (chapter 16).
        await using var connection = await db.Open();
        await Db.Sql(connection, null, "INSERT INTO payments VALUES ($1, $2, $3, 'authorized', 1) ON CONFLICT (idempotency_key) DO NOTHING",
            request.Key, request.OrderId, request.AmountCents).ExecuteNonQueryAsync();
        return Results.Json(new { authorized = true });
    });
}
