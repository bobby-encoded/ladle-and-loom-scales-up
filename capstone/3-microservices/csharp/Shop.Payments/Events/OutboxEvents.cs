namespace Shop.Payments.Events;

static class OutboxEvents
{
    // How far the relay has got. Events are no longer pulled by readers: the relay pushes them to the
    // broker (see OutboxRelay/Relay.cs), and each reader has its own queue there.
    public static void Map(WebApplication app) => app.MapGet("/outbox", async (Db db) =>
    {
        await using var connection = await db.Open();
        await using var reader = await Db.Sql(connection, null, "SELECT count(*), count(published_at) FROM outbox").ExecuteReaderAsync();
        await reader.ReadAsync();
        return Results.Json(new { saved = reader.GetInt64(0), published = reader.GetInt64(1) });
    });
}
