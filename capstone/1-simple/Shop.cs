#:package Npgsql@11.0.0
// Build 1: the simple shop. One program, one database, one transaction per checkout.
//
// This is where almost every system should start, and where many should stay.
// Run it:  docker compose up -d --wait   (in the capstone folder), then:  dotnet run Shop.cs
using System.Globalization;
using Npgsql;

const string Database = "Host=localhost;Port=55440;Username=loom;Password=local-lab-only;Database=simple";
const string DeclinedCard = "4000-0002";

const string Schema = """
    DROP TABLE IF EXISTS payments, orders, stock, products;
    CREATE TABLE products (sku text PRIMARY KEY, name text NOT NULL, price_cents int NOT NULL);
    CREATE TABLE stock    (sku text PRIMARY KEY REFERENCES products, qty int NOT NULL CHECK (qty >= 0));
    CREATE TABLE orders   (order_id int PRIMARY KEY, customer text NOT NULL, sku text NOT NULL REFERENCES products,
                           total_cents int NOT NULL, status text NOT NULL);
    CREATE TABLE payments (order_id int PRIMARY KEY REFERENCES orders, amount_cents int NOT NULL, status text NOT NULL);
    INSERT INTO products VALUES ('LL-POUR-SET', 'Ceramic pour-over set', 6450),
                                ('LL-LINEN-THROW', 'Linen throw blanket', 11900),
                                ('LL-OAK-LADLE', 'Oak ladle', 2400);
    INSERT INTO stock VALUES ('LL-POUR-SET', 3), ('LL-LINEN-THROW', 1), ('LL-OAK-LADLE', 5);
    """;

await using var db = new NpgsqlConnection(Database);
await db.OpenAsync();
await Run(Schema);
await TheDay();

string Money(long cents) =>
    "$" + (cents / 100).ToString("N0", CultureInfo.InvariantCulture) + "." + (cents % 100).ToString("D2");

// A stand-in for the card company. A real one is a slow call over the internet that can time out,
// which is the first thing that goes wrong with this design: see the note in Checkout().
bool CardProviderCharge(string card, long amountCents) => card != DeclinedCard;

async Task Run(string sql, params object[] args)
{
    await using var command = new NpgsqlCommand(sql, db);
    foreach (var arg in args) command.Parameters.AddWithValue(arg);
    await command.ExecuteNonQueryAsync();
}

async Task<object?> Scalar(string sql, params object[] args)
{
    await using var command = new NpgsqlCommand(sql, db);
    foreach (var arg in args) command.Parameters.AddWithValue(arg);
    return await command.ExecuteScalarAsync();
}

async Task<string> Checkout(int orderId, string customer, string sku, string card)
{
    // Everything below happens in ONE database transaction. If any step fails, the database undoes
    // all of it. No order without stock, no stock taken without an order. That guarantee is free here,
    // and it is exactly what builds 2 and 3 have to work to keep.
    await using var transaction = await db.BeginTransactionAsync();

    // One statement reads and writes the count, and refuses to go below zero. Two checkouts
    // racing for the last throw cannot both win (chapter 7, "atomic update").
    // Other scenario: if you SELECT the qty first and UPDATE after, two shoppers can both
    // read 1 and both buy it.
    var taken = await Scalar("UPDATE stock SET qty = qty - 1 WHERE sku = $1 AND qty >= 1 RETURNING sku", sku);
    if (taken is null)
    {
        await transaction.RollbackAsync();
        return "sold out, not charged";
    }
    var price = (int)(await Scalar("SELECT price_cents FROM products WHERE sku = $1", sku))!;
    await Run("INSERT INTO orders VALUES ($1, $2, $3, $4, 'confirmed')", orderId, customer, sku, price);

    // Other scenario: this call goes out to another company while our transaction is open and
    // the stock row is locked. If the provider takes 30 seconds, so does everyone else who
    // wants that product. Fine for a small shop. It is the reason build 3 authorizes the card
    // outside any database transaction.
    if (!CardProviderCharge(card, price))
    {
        await transaction.RollbackAsync();
        return "card declined, nothing reserved";
    }
    await Run("INSERT INTO payments VALUES ($1, $2, 'captured')", orderId, price);
    await transaction.CommitAsync();
    return "confirmed";
}

async Task<string> OrderPage(int orderId)
{
    // One query, one JOIN. The database stitches the order, the product and the payment together.
    // Build 3 has to do this stitching itself, across three services.
    await using var command = new NpgsqlCommand("""
        SELECT o.customer, p.name, o.total_cents, o.status, COALESCE(pay.status, 'none')
        FROM orders o JOIN products p USING (sku) LEFT JOIN payments pay USING (order_id)
        WHERE o.order_id = $1
        """, db);
    command.Parameters.AddWithValue(orderId);
    await using var reader = await command.ExecuteReaderAsync();
    await reader.ReadAsync();
    return $"order {orderId}: {reader.GetString(0)}, {reader.GetString(1)}, {Money(reader.GetInt32(2))},"
        + $" order {reader.GetString(3)}, payment {reader.GetString(4)}";
}

async Task<string> SalesReport()
{
    await using var command = new NpgsqlCommand("""
        SELECT count(*), COALESCE(sum(pay.amount_cents), 0)
        FROM orders o JOIN payments pay USING (order_id) WHERE pay.status = 'captured'
        """, db);
    await using var reader = await command.ExecuteReaderAsync();
    await reader.ReadAsync();
    return $"{reader.GetInt64(0)} orders paid, {Money(reader.GetInt64(1))}";
}

async Task<string> StockLevels()
{
    var levels = new List<string>();
    await using var command = new NpgsqlCommand("SELECT sku, qty FROM stock ORDER BY sku", db);
    await using var reader = await command.ExecuteReaderAsync();
    while (await reader.ReadAsync()) levels.Add($"{reader.GetString(0)} {reader.GetInt32(1)}");
    return string.Join(", ", levels);
}

async Task TheDay()
{
    Console.WriteLine("Build 1: one app, one database, one transaction per checkout\n");
    Console.WriteLine("  3141  maya buys a pour-over set      -> " + await Checkout(3141, "maya", "LL-POUR-SET", "4242-0001"));
    Console.WriteLine("  2718  leo buys the last linen throw  -> " + await Checkout(2718, "leo", "LL-LINEN-THROW", "4242-0002"));
    Console.WriteLine("  2719  maya wants a linen throw too   -> " + await Checkout(2719, "maya", "LL-LINEN-THROW", "4242-0001"));
    Console.WriteLine("  2720  leo's card is declined         -> " + await Checkout(2720, "leo", "LL-OAK-LADLE", DeclinedCard));
    Console.WriteLine();
    Console.WriteLine("  order page    " + await OrderPage(3141));
    Console.WriteLine("  sales report  " + await SalesReport());
    Console.WriteLine("  stock         " + await StockLevels());
    Console.WriteLine("  orders        " + await Scalar("SELECT count(*) FROM orders WHERE status = 'confirmed'") + " confirmed");
    Console.WriteLine();
    Console.WriteLine("  network calls in one checkout: 0   databases: 1   things to deploy: 1");
    Console.WriteLine("  a change to the stock table can break: any query in this file");
}
