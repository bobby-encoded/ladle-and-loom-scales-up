using Npgsql;

namespace Shop.Storefront;

// This service's own database. No other service connects to it.
//
// Each service has a file like this one. They look alike, and they are deliberately not shared: a
// shared data library between services is a way for one service's change to break another.
sealed class Db(IConfiguration configuration)
{
    readonly NpgsqlDataSource source = NpgsqlDataSource.Create(configuration.GetConnectionString("ordersdb")!);

    public ValueTask<NpgsqlConnection> Open() => source.OpenConnectionAsync();

    public static NpgsqlCommand Sql(NpgsqlConnection db, NpgsqlTransaction? transaction, string sql, params object[] args)
    {
        var command = new NpgsqlCommand(sql, db, transaction);
        foreach (var arg in args) command.Parameters.AddWithValue(arg);
        return command;
    }
}
