using System.Text.Json;
using Npgsql;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Shop.Storefront.SalesReport;

namespace Shop.Storefront.PaymentEvents;

// The storefront's reader of payment events: its own queue on the broker, feeding the sales read model.
//
//   payments.events (exchange)  -->  storefront.sales-report (this service's queue)
//                                          |  a message we reject
//                                          v
//                                   storefront.sales-report.dead (the dead-letter queue)
//
// Three rules do the work (chapters 16, 17 and 20):
//   - acknowledge a message only after it has been applied, so a crash in between means it comes again;
//   - applying it twice is harmless, because the read model keeps the highest version;
//   - a message that can never be understood is rejected to the dead-letter queue, so it doesn't block
//     everything behind it.
sealed class Consumer(Db db, IConfiguration configuration) : BackgroundService
{
    public const string Exchange = "payments.events";
    public const string Queue = "storefront.sales-report";
    public const string DeadLetters = Queue + ".dead";

    public string? Address { get; } = configuration.GetConnectionString("broker");

    public Task<IConnection> Connect() => new ConnectionFactory { Uri = new Uri(Address!) }.CreateConnectionAsync();

    public static async Task<IChannel> OpenChannel(IConnection connection)
    {
        var channel = await connection.CreateChannelAsync();
        await channel.ExchangeDeclareAsync(Exchange, ExchangeType.Fanout, durable: true);
        // The dead-letter queue first, then the main queue pointing at it. A message this service
        // rejects is moved there by the broker itself.
        await channel.ExchangeDeclareAsync(DeadLetters, ExchangeType.Fanout, durable: true);
        await channel.QueueDeclareAsync(DeadLetters, durable: true, exclusive: false, autoDelete: false);
        await channel.QueueBindAsync(DeadLetters, DeadLetters, "");
        await channel.QueueDeclareAsync(Queue, durable: true, exclusive: false, autoDelete: false,
            arguments: new Dictionary<string, object?> { ["x-dead-letter-exchange"] = DeadLetters });
        await channel.QueueBindAsync(Queue, Exchange, "");
        return channel;
    }

    // Apply one message. Returns "applied", or "dead-letter" for a message that can never be applied.
    public static async Task<string> Handle(NpgsqlConnection database, ReadOnlyMemory<byte> body)
    {
        PaymentEvent paymentEvent;
        try
        {
            var json = JsonDocument.Parse(body).RootElement;
            paymentEvent = new PaymentEvent(json.GetProperty("event_id").GetInt32(), json.GetProperty("order_id").GetInt32(),
                json.GetProperty("status").GetString()!, json.GetProperty("amount_cents").GetInt32(), json.GetProperty("version").GetInt32());
        }
        catch (Exception unreadable) when (unreadable is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            // A permanent failure: retrying will never help. Park it, with the others untouched.
            // Other scenario: a temporary failure, such as the database being down, should NOT come
            // here. That one throws, the message is not acknowledged, and the broker delivers it again.
            return "dead-letter";
        }
        await ReadModel.Apply(database, [paymentEvent]);
        return "applied";
    }

    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        if (Address is null) return;
        while (!stopping.IsCancellationRequested)
        {
            try
            {
                await using var connection = await Connect();
                await using var channel = await OpenChannel(connection);
                await using var database = await db.Open();
                // One message at a time, in the order the broker delivers them.
                await channel.BasicQosAsync(0, 1, false);
                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += async (_, delivery) =>
                {
                    if (await Handle(database, delivery.Body) == "applied") await channel.BasicAckAsync(delivery.DeliveryTag, false);
                    else await channel.BasicRejectAsync(delivery.DeliveryTag, requeue: false);
                };
                await channel.BasicConsumeAsync(Queue, autoAck: false, consumer);
                await Task.Delay(Timeout.Infinite, stopping);
            }
            catch (Exception) when (!stopping.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(1), stopping);
            }
        }
    }

    public async Task<uint> DeadLetterCount()
    {
        await using var connection = await Connect();
        await using var channel = await OpenChannel(connection);
        return (await channel.QueueDeclarePassiveAsync(DeadLetters)).MessageCount;
    }

    public async Task EmptyQueues()
    {
        await using var connection = await Connect();
        await using var channel = await OpenChannel(connection);
        await channel.QueuePurgeAsync(Queue);
        await channel.QueuePurgeAsync(DeadLetters);
    }
}
