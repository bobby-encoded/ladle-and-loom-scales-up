using System.Text.Json;
using Npgsql;
using Shop.Storefront;
using Shop.Storefront.Admin;
using Shop.Storefront.Checkout;
using Shop.Storefront.PaymentEvents;
using Shop.Storefront.SalesReport;
using Xunit;

namespace Shop.Tests;

// Tests for the saga, with stand-ins for the other two services. They check the decisions: what is
// undone, and in what order, when a step fails. Needs the storefront's own database only
// (docker compose up -d --wait db, in the capstone folder).
public class SagaTests
{
    const string OrdersDb = "Host=localhost;Port=55440;Username=loom;Password=local-lab-only;Database=orders_db";

    sealed class FakeServices(int? reserve = 200, int? authorize = 200) : IServices
    {
        public List<string> Seen { get; } = [];
        public int Calls => Seen.Count;

        Task<(int? Status, JsonElement? Payload)> Answer(string path)
        {
            Seen.Add(path);
            int? status = path switch { "/reserve" => reserve, "/authorize" => authorize, _ => 200 };
            return Task.FromResult<(int?, JsonElement?)>((status, null));
        }

        public Task<(int? Status, JsonElement? Payload)> Stock(string path, object? body = null) => Answer(path);
        public Task<(int? Status, JsonElement? Payload)> Payments(string path, object? body = null) => Answer(path);
    }

    static async Task<NpgsqlConnection> FreshOrdersDatabase()
    {
        var db = new NpgsqlConnection(OrdersDb);
        await db.OpenAsync();
        await new NpgsqlCommand(ResetStorefront.Schema, db).ExecuteNonQueryAsync();
        return db;
    }

    static async Task<string> OrderStatus(NpgsqlConnection db, int orderId) =>
        (string)(await new NpgsqlCommand($"SELECT status FROM orders WHERE order_id = {orderId}", db).ExecuteScalarAsync())!;

    [Fact]
    public async Task A_good_checkout_reserves_then_authorizes_then_captures()
    {
        await using var db = await FreshOrdersDatabase();
        var services = new FakeServices();
        Assert.Equal("confirmed", await Saga.Run(db, services, 1, "maya", "LL-POUR-SET", "4242"));
        Assert.Equal(["/reserve", "/authorize", "/capture"], services.Seen);
        Assert.Equal("confirmed", await OrderStatus(db, 1));
    }

    [Fact]
    public async Task Sold_out_never_touches_the_card()
    {
        await using var db = await FreshOrdersDatabase();
        var services = new FakeServices(reserve: 409);
        Assert.Equal("sold out, not charged", await Saga.Run(db, services, 1, "maya", "LL-POUR-SET", "4242"));
        Assert.Equal(["/reserve"], services.Seen);
        Assert.Equal("cancelled", await OrderStatus(db, 1));
    }

    [Fact]
    public async Task A_declined_card_releases_the_stock()
    {
        await using var db = await FreshOrdersDatabase();
        var services = new FakeServices(authorize: 402);
        Assert.Equal("card declined, nothing reserved", await Saga.Run(db, services, 1, "leo", "LL-OAK-LADLE", "4000-0002"));
        Assert.Equal(["/reserve", "/authorize", "/release"], services.Seen);
    }

    [Fact]
    public async Task Payments_unreachable_releases_the_stock()
    {
        await using var db = await FreshOrdersDatabase();
        var services = new FakeServices(authorize: null);
        Assert.StartsWith("payments unavailable", await Saga.Run(db, services, 1, "maya", "LL-OAK-LADLE", "4242"));
        Assert.Equal("/release", services.Seen[^1]);
        Assert.Equal("cancelled", await OrderStatus(db, 1));
    }

    [Fact]
    public async Task A_payment_event_from_the_broker_updates_the_report()
    {
        await using var db = await FreshOrdersDatabase();
        var body = """{"event_id": 1, "order_id": 7, "status": "captured", "amount_cents": 6450, "version": 2}"""u8.ToArray();
        Assert.Equal("applied", await Consumer.Handle(db, body));
        Assert.Equal("applied", await Consumer.Handle(db, body));
        Assert.Equal((1L, 6450L), await ReadModel.Totals(db));
    }

    [Fact]
    public async Task A_message_that_cannot_be_read_is_dead_lettered()
    {
        await using var db = await FreshOrdersDatabase();
        Assert.Equal("dead-letter", await Consumer.Handle(db, "this is not a payment event"u8.ToArray()));
        Assert.Equal("dead-letter", await Consumer.Handle(db, """{"order_id": 7}"""u8.ToArray()));
        Assert.Equal((0L, 0L), await ReadModel.Totals(db));
    }

    [Fact]
    public async Task An_old_event_never_replaces_a_newer_one()
    {
        await using var db = await FreshOrdersDatabase();
        await ReadModel.Apply(db, [new PaymentEvent(2, 7, "refunded", 6450, 3)]);
        await ReadModel.Apply(db, [new PaymentEvent(1, 7, "captured", 6450, 2)]);
        Assert.Equal((0L, 0L), await ReadModel.Totals(db));
        Assert.Equal(2, await ReadModel.Position(db));
    }
}
