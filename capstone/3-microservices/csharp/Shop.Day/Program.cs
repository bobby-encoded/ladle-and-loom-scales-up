// The scripted day for build 3. It is only an HTTP client: it talks to the three running services
// and prints what happened. The services can be the C# ones or the Python ones, because they offer
// the same HTTP interface.
//
// Start the services first (aspire run, in the csharp folder), then:  dotnet run --project Shop.Day
using System.Net.Http.Json;
using System.Text.Json;

string Url(string name, string fallback) => Environment.GetEnvironmentVariable(name) ?? fallback;
var storefront = Url("STOREFRONT_URL", "http://localhost:55450");
var stock = Url("STOCK_URL", "http://localhost:55451");
var payments = Url("PAYMENTS_URL", "http://localhost:55452");
const string DeclinedCard = "4000-0002";

using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
var snakeCase = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

async Task<JsonElement> Call(string url, object? body = null)
{
    using var response = body is null ? await http.GetAsync(url) : await http.PostAsJsonAsync(url, body, snakeCase);
    var text = await response.Content.ReadAsStringAsync();
    return JsonDocument.Parse(text.Length > 0 ? text : "{}").RootElement;
}

Task<JsonElement> Checkout(int orderId, string customer, string sku, string card) =>
    Call(storefront + "/checkout", new { OrderId = orderId, Customer = customer, Sku = sku, Card = card });
async Task<string?> Result(Task<JsonElement> checkout) => (await checkout).GetProperty("result").GetString();
async Task<string?> OrderPage(int orderId) => (await Call($"{storefront}/orders/{orderId}/page")).GetProperty("page").GetString();
async Task<string?> SalesReport() => (await Call(storefront + "/reports/sales")).GetProperty("report").GetString();
async Task<long> EventsPublished() => (await Call(payments + "/outbox")).GetProperty("published").GetInt64();
Task<JsonElement> ReadModel() => Call(storefront + "/read-model");

// Events travel through the broker in the background, so "has it arrived yet?" is a real question.
// Ask until the answer is yes, with a limit. Sleeping for a fixed time and hoping is how tests become
// unreliable.
async Task WaitUntil(Func<Task<bool>> isTrue, string what)
{
    for (var attempt = 0; attempt < 100; attempt++)
    {
        if (await isTrue()) return;
        await Task.Delay(100);
    }
    throw new TimeoutException($"gave up waiting for {what}");
}

async Task<string?> StockLevels() => (await Call(stock + "/levels")).GetProperty("levels").GetString();

foreach (var service in new[] { storefront, stock, payments }) await Call(service + "/admin/reset", new { });

Console.WriteLine("Build 3: three services over HTTP, three databases, a saga for each checkout\n");
var first = await Checkout(3141, "maya", "LL-POUR-SET", "4242-0001");
Console.WriteLine("  3141  maya buys a pour-over set      -> " + first.GetProperty("result").GetString());
Console.WriteLine("  2718  leo buys the last linen throw  -> " + await Result(Checkout(2718, "leo", "LL-LINEN-THROW", "4242-0002")));
Console.WriteLine("  2719  maya wants a linen throw too   -> " + await Result(Checkout(2719, "maya", "LL-LINEN-THROW", "4242-0001")));
Console.WriteLine("  2720  leo's card is declined         -> " + await Result(Checkout(2720, "leo", "LL-OAK-LADLE", DeclinedCard)));
await WaitUntil(async () => await EventsPublished() == 2 && (await ReadModel()).GetProperty("position").GetInt32() == 2, "the payment events to arrive");
Console.WriteLine();
Console.WriteLine("  order page    " + await OrderPage(3141));
Console.WriteLine("  sales report  " + await SalesReport());
Console.WriteLine("  stock         " + await StockLevels());
Console.WriteLine("  orders        " + (await Call(storefront + "/orders/confirmed")).GetProperty("count").GetInt64() + " confirmed");
Console.WriteLine();
Console.WriteLine($"  payment events through the broker: {await EventsPublished()} published, {(await ReadModel()).GetProperty("position").GetInt32()} applied to the sales report");
await Call(payments + "/admin/publish-garbage", new { });
await WaitUntil(async () => (await ReadModel()).GetProperty("dead_lettered").GetInt32() == 1, "the unreadable message to be set aside");
Console.WriteLine($"  a message the storefront can't read arrives -> dead-lettered: {(await ReadModel()).GetProperty("dead_lettered").GetInt32()} | sales report: {await SalesReport()}");
await Call(payments + "/authorize", new { Key = "order-3141-payment", OrderId = 3141, Card = "4242-0001", AmountCents = 6450 });
Console.WriteLine("  order 3141's payment is sent again with the same key -> payment rows for that order: "
    + (await Call(payments + "/count/3141")).GetProperty("count").GetInt64());
await Call(payments + "/admin/down", new { Down = true });
Console.WriteLine("  the payments service goes down");
Console.WriteLine("  2721  maya buys an oak ladle         -> " + await Result(Checkout(2721, "maya", "LL-OAK-LADLE", "4242-0001")));
Console.WriteLine("  order page    " + await OrderPage(3141));
Console.WriteLine("  sales report  " + await SalesReport() + " (from the read model, no call to payments)");
Console.WriteLine("  stock         " + await StockLevels());
await Call(payments + "/admin/down", new { Down = false });
Console.WriteLine();
Console.WriteLine($"  network calls in one checkout: {first.GetProperty("network_calls").GetInt32()}   databases: 3   things to deploy: 3");
Console.WriteLine("  a change to the stock table can break: the stock service, and nothing else");
