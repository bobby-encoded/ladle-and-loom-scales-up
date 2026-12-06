using System.Text.Json;
using Npgsql;
using RabbitMQ.Client;

namespace Shop.Payments.OutboxRelay;

// The outbox relay (chapter 18): copies events from the outbox table to the broker, in order.
//
// The capture route saved the event in the same transaction as the payment. This loop is the second
// half: it publishes each saved event, and marks the row only after the broker has confirmed it.
sealed class Relay(Db db, Broker broker) : BackgroundService
{
    static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(200);

    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        if (broker.Address is null) return;
        while (!stopping.IsCancellationRequested)
        {
            try
            {
                await using var connection = await broker.Connect();
                await using var channel = await Broker.OpenChannel(connection);
                await using var database = await db.Open();
                while (!stopping.IsCancellationRequested)
                {
                    await PublishPending(database, (body) => channel.BasicPublishAsync(Broker.Exchange, "", false,
                        new BasicProperties { Persistent = true, ContentType = "application/json" }, body).AsTask());
                    await Task.Delay(Poll, stopping);
                }
            }
            catch (Exception) when (!stopping.IsCancellationRequested)
            {
                // The broker or the database went away. Wait and start again. Nothing is lost:
                // unpublished rows are still in the outbox.
                await Task.Delay(TimeSpan.FromSeconds(1), stopping);
            }
        }
    }

    // If the process dies after publishing and before the UPDATE, the row is published again on the
    // next pass. So this is at-least-once delivery, and every reader must cope with a repeat
    // (chapter 16). The reader in the storefront does, with the version number.
    public static async Task<int> PublishPending(NpgsqlConnection database, Func<byte[], Task> publish)
    {
        var pending = new List<(int EventId, byte[] Body)>();
        await using (var reader = await Db.Sql(database, null,
            "SELECT event_id, order_id, status, amount_cents, version FROM outbox WHERE published_at IS NULL ORDER BY event_id").ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
                pending.Add((reader.GetInt32(0), JsonSerializer.SerializeToUtf8Bytes(new
                {
                    event_id = reader.GetInt32(0), order_id = reader.GetInt32(1), status = reader.GetString(2),
                    amount_cents = reader.GetInt32(3), version = reader.GetInt32(4),
                })));
        }
        foreach (var (eventId, body) in pending)
        {
            await publish(body);
            await Db.Sql(database, null, "UPDATE outbox SET published_at = now() WHERE event_id = $1", eventId).ExecuteNonQueryAsync();
        }
        return pending.Count;
    }
}
