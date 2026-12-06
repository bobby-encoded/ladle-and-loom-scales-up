using RabbitMQ.Client;

namespace Shop.Payments.OutboxRelay;

// The message broker, as the payments service sees it: one place to publish payment events.
//
// The names here are the contract with every reader. An "exchange" is where events are published.
// Each reader binds its own queue to it and gets its own copy, so payments never needs to know who is
// reading. On Azure this is a Service Bus topic and its subscriptions; on AWS, an SNS topic with SQS queues.
sealed class Broker(IConfiguration configuration)
{
    public const string Exchange = "payments.events";

    // No address configured means no broker: the service still runs, and its own tests need nothing else.
    public string? Address { get; } = configuration.GetConnectionString("broker");

    public Task<IConnection> Connect() => new ConnectionFactory { Uri = new Uri(Address!) }.CreateConnectionAsync();

    public static async Task<IChannel> OpenChannel(IConnection connection)
    {
        // Publisher confirms: a publish now waits for the broker to say it has the message. Without
        // this, a message can be lost on the way and the relay would still mark the row as published.
        var channel = await connection.CreateChannelAsync(new CreateChannelOptions(
            publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true));
        // Declaring is safe to repeat: it creates the exchange if it's missing and does nothing otherwise.
        await channel.ExchangeDeclareAsync(Exchange, ExchangeType.Fanout, durable: true);
        return channel;
    }
}
