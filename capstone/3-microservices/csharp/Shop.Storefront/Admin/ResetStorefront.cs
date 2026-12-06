using Shop.Storefront.PaymentEvents;

namespace Shop.Storefront.Admin;

static class ResetStorefront
{
    public const string Schema = """
        DROP TABLE IF EXISTS sales_report, relay_position, checkout_sagas, orders, products;
        CREATE TABLE products (sku text PRIMARY KEY, name text NOT NULL, price_cents int NOT NULL);
        CREATE TABLE orders   (order_id int PRIMARY KEY, customer text NOT NULL, sku text NOT NULL,
                               total_cents int NOT NULL, status text NOT NULL);
        CREATE TABLE checkout_sagas (order_id int NOT NULL, step text NOT NULL, outcome text NOT NULL,
                                     at timestamptz NOT NULL DEFAULT now());
        CREATE TABLE sales_report   (order_id int PRIMARY KEY, status text NOT NULL, amount_cents int NOT NULL, version int NOT NULL);
        CREATE TABLE relay_position (source text PRIMARY KEY, last_event_id int NOT NULL);
        INSERT INTO relay_position VALUES ('payments', 0);
        INSERT INTO products VALUES ('LL-POUR-SET', 'Ceramic pour-over set', 6450),
                                    ('LL-LINEN-THROW', 'Linen throw blanket', 11900),
                                    ('LL-OAK-LADLE', 'Oak ladle', 2400);
        """;

    public static void Map(WebApplication app) => app.MapPost("/admin/reset", async (Db db, Consumer consumer) =>
    {
        await using var connection = await db.Open();
        await Db.Sql(connection, null, Schema).ExecuteNonQueryAsync();
        // Empty this service's queues too, so that every run of the day starts from nothing.
        if (consumer.Address is not null) await consumer.EmptyQueues();
        return Results.Json(new { reset = true });
    });
}
