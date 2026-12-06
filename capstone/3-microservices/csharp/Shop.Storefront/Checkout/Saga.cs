using Npgsql;

namespace Shop.Storefront.Checkout;

// The checkout saga (chapter 15). What build 1 did in one database transaction is done here as steps,
// each written to a log, each with an undo.
static class Saga
{
    // The saga log. If this process died mid-checkout, a recovery job would read this table, find the
    // sagas with no "finished" line, and either complete or undo them. Without it, the undo lives only
    // in this method's memory and dies with the process.
    static Task Log(NpgsqlConnection db, int orderId, string step, string outcome) =>
        Db.Sql(db, null, "INSERT INTO checkout_sagas (order_id, step, outcome) VALUES ($1, $2, $3)", orderId, step, outcome).ExecuteNonQueryAsync();

    public static async Task<string> Run(NpgsqlConnection db, IServices services, int orderId, string customer, string sku, string card)
    {
        var price = (int)(await Db.Sql(db, null, "SELECT price_cents FROM products WHERE sku = $1", sku).ExecuteScalarAsync())!;
        var key = $"order-{orderId}-payment";
        await Db.Sql(db, null, "INSERT INTO orders VALUES ($1, $2, $3, $4, 'pending')", orderId, customer, sku, price).ExecuteNonQueryAsync();
        await Log(db, orderId, "create order", "ok");

        // Step order matters: do the thing that is easy to undo first. Releasing stock is free.
        // Refunding a card is slow and shows on a statement.
        var (status, _) = await services.Stock("/reserve", new { OrderId = orderId, Sku = sku });
        await Log(db, orderId, "reserve stock", $"{status}");
        if (status != 200) return await Undo(db, services, orderId, reserved: false, "sold out, not charged");

        (status, _) = await services.Payments("/authorize", new { Key = key, OrderId = orderId, Card = card, AmountCents = price });
        await Log(db, orderId, "authorize payment", $"{status}");
        if (status == 402) return await Undo(db, services, orderId, reserved: true, "card declined, nothing reserved");
        // Other scenario: instead of cancelling, keep the order "pending" and retry the payment for a
        // few minutes. That is kinder to the customer and needs the recovery job to be real.
        if (status != 200) return await Undo(db, services, orderId, reserved: true, "payments unavailable: stock released, order cancelled");

        await Db.Sql(db, null, "UPDATE orders SET status = 'confirmed' WHERE order_id = $1", orderId).ExecuteNonQueryAsync();
        await Log(db, orderId, "confirm order", "ok");
        // From here on the saga only goes forward. A failed capture is retried later with the same key;
        // the order is not cancelled, because the customer has already been told "confirmed".
        await services.Payments("/capture", new { Key = key });
        await Log(db, orderId, "capture payment", "finished");
        return "confirmed";
    }

    static async Task<string> Undo(NpgsqlConnection db, IServices services, int orderId, bool reserved, string result)
    {
        if (reserved)
        {
            await services.Stock("/release", new { OrderId = orderId });
            await Log(db, orderId, "undo: release stock", "ok");
        }
        await Db.Sql(db, null, "UPDATE orders SET status = 'cancelled' WHERE order_id = $1", orderId).ExecuteNonQueryAsync();
        await Log(db, orderId, "undo: cancel order", "finished");
        return result;
    }
}
