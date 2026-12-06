using RabbitMQ.Client;
using Shop.Payments.OutboxRelay;

namespace Shop.Payments.Admin;

record DownRequest(bool Down);

static class DemoSwitches
{
    public static bool Down { get; private set; }

    const string Schema = """
        DROP TABLE IF EXISTS outbox, payments;
        CREATE TABLE payments (idempotency_key text PRIMARY KEY, order_id int NOT NULL, amount_cents int NOT NULL,
                               status text NOT NULL, version int NOT NULL);
        CREATE TABLE outbox   (event_id serial PRIMARY KEY, order_id int NOT NULL, status text NOT NULL,
                               amount_cents int NOT NULL, version int NOT NULL, published_at timestamptz);
        """;

    public static void Map(WebApplication app)
    {
        app.MapPost("/admin/reset", async (Db db) =>
        {
            await using var connection = await db.Open();
            await Db.Sql(connection, null, Schema).ExecuteNonQueryAsync();
            Down = false;
            return Results.Json(new { reset = true });
        });

        // For the demo only: put a message on the exchange that no reader can understand, to show what
        // a reader does with it (chapter 20).
        app.MapPost("/admin/publish-garbage", async (Broker broker) =>
        {
            await using var connection = await broker.Connect();
            await using var channel = await Broker.OpenChannel(connection);
            await channel.BasicPublishAsync(Broker.Exchange, "", false, new BasicProperties { Persistent = true },
                "this is not a payment event"u8.ToArray());
            return Results.Json(new { published = true });
        });

        // For the demo only. Real services don't have an off switch on the network.
        app.MapPost("/admin/down", (DownRequest request) =>
        {
            Down = request.Down;
            return Results.Json(new { down = Down });
        });
    }
}
