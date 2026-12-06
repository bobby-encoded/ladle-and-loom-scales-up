namespace Shop.Payments.Capture;

record CaptureRequest(string Key);

static class CapturePayment
{
    public static void Map(WebApplication app) => app.MapPost("/capture", async (CaptureRequest request, Db db) =>
    {
        // The outbox (chapter 18): the payment row and the event about it are saved in ONE transaction,
        // so there is never a captured payment that nobody was told about.
        // Other scenario: "update the row, then publish to a broker" loses the event if the process
        // dies between the two lines.
        // The event is not sent from here. A relay publishes it to the broker afterwards.
        await using var connection = await db.Open();
        await using var transaction = await connection.BeginTransactionAsync();
        int? orderId = null;
        int amount = 0, version = 0;
        await using (var reader = await Db.Sql(connection, transaction,
            "UPDATE payments SET status = 'captured', version = version + 1 WHERE idempotency_key = $1 AND status = 'authorized'"
            + " RETURNING order_id, amount_cents, version", request.Key).ExecuteReaderAsync())
        {
            if (await reader.ReadAsync()) (orderId, amount, version) = (reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2));
        }
        if (orderId is not null)
            await Db.Sql(connection, transaction, "INSERT INTO outbox (order_id, status, amount_cents, version) VALUES ($1, 'captured', $2, $3)",
                orderId, amount, version).ExecuteNonQueryAsync();
        await transaction.CommitAsync();
        return Results.Json(new { captured = true });
    });
}
