using System.Globalization;
using Npgsql;

namespace Shop.Platform;

// The few things every module shares: how to connect, and how to act as a module.
//
// Keep this project tiny. Anything that lands here is shared by every module, so every module depends
// on it, and a "Common" project that grows is how a modular monolith turns back into a tangle.
public sealed class Db(NpgsqlConnection connection) : IAsyncDisposable
{
    public const string Database = "Host=localhost;Port=55440;Username=loom;Password=local-lab-only;Database=modular";

    public NpgsqlConnection Connection => connection;

    public static async Task<Db> Connect()
    {
        var opened = new NpgsqlConnection(Database);
        await opened.OpenAsync();
        return new Db(opened);
    }

    public ValueTask DisposeAsync() => connection.DisposeAsync();

    public Task Reset() => Run(Schema.Sql);

    public static string Money(long cents) =>
        "$" + (cents / 100).ToString("N0", CultureInfo.InvariantCulture) + "." + (cents % 100).ToString("D2");

    NpgsqlCommand Command(string sql, object[] args)
    {
        var command = new NpgsqlCommand(sql, connection);
        foreach (var arg in args) command.Parameters.AddWithValue(arg);
        return command;
    }

    public async Task Run(string sql, params object[] args)
    {
        await using var command = Command(sql, args);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<object?> Scalar(string sql, params object[] args)
    {
        await using var command = Command(sql, args);
        return await command.ExecuteScalarAsync();
    }

    public async Task<object[]?> Row(string sql, params object[] args)
    {
        await using var command = Command(sql, args);
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return null;
        var values = new object[reader.FieldCount];
        reader.GetValues(values);
        return values;
    }

    public async Task<List<object[]>> Rows(string sql, params object[] args)
    {
        var rows = new List<object[]>();
        await using var command = Command(sql, args);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var values = new object[reader.FieldCount];
            reader.GetValues(values);
            rows.Add(values);
        }
        return rows;
    }

    // Everything inside the block runs with that module's database rights and no others.
    // Other scenario: without roles the boundary is only a convention. Here there are two guards.
    // The compiler refuses a call into another module's internal classes, and the database refuses
    // a query against another module's tables.
    public async Task<T> AsModule<T>(string module, Func<Task<T>> work)
    {
        await Run($"SET ROLE {module}_module");
        var result = await work();
        await Run("RESET ROLE");
        return result;
    }
}
