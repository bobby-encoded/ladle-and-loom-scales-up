// Build 2: the modular monolith, laid out as a real solution.
//
//   Shop.<Module>/<Module>Api.cs     the module's interface: its only public type
//   Shop.<Module>/<Feature>/         one folder per feature (a "vertical slice"), all internal
//   Shop.Platform/                   the little that everything shares
//   Shop.Host/                       starts the app and runs the day
//
// Run it from the csharp folder:  dotnet run --project Shop.Host
using Shop.Ordering;
using Shop.Payments;
using Shop.Platform;
using Shop.Reporting;
using Shop.Stock;

await using var db = await Db.Connect();
await db.Reset();

Console.WriteLine("Build 2: one app, a schema and a database role per module, still one transaction per checkout\n");
Console.WriteLine("  3141  maya buys a pour-over set      -> " + await OrderingApi.Checkout(db, 3141, "maya", "LL-POUR-SET", "4242-0001"));
Console.WriteLine("  2718  leo buys the last linen throw  -> " + await OrderingApi.Checkout(db, 2718, "leo", "LL-LINEN-THROW", "4242-0002"));
Console.WriteLine("  2719  maya wants a linen throw too   -> " + await OrderingApi.Checkout(db, 2719, "maya", "LL-LINEN-THROW", "4242-0001"));
Console.WriteLine("  2720  leo's card is declined         -> " + await OrderingApi.Checkout(db, 2720, "leo", "LL-OAK-LADLE", PaymentsApi.DeclinedCard));
Console.WriteLine();
Console.WriteLine("  order page    " + await OrderingApi.OrderPage(db, 3141));
Console.WriteLine("  sales report  " + await ReportingApi.SalesReport(db));
Console.WriteLine("  stock         " + await StockApi.Levels(db));
Console.WriteLine("  orders        " + await OrderingApi.ConfirmedCount(db) + " confirmed");
Console.WriteLine();
Console.WriteLine("  the old cart code reads the stock table from the ordering module -> " + await OrderingApi.CartCheckTheOldWay(db, "LL-OAK-LADLE"));
await StockApi.CountPerRegion(db);
Console.WriteLine("  stock is now counted per region; code edited: the stock module only");
Console.WriteLine("  2721  maya buys an oak ladle after   -> " + await OrderingApi.Checkout(db, 2721, "maya", "LL-OAK-LADLE", "4242-0001"));
Console.WriteLine();
Console.WriteLine("  network calls in one checkout: 0   databases: 1   things to deploy: 1");
Console.WriteLine("  a change to the stock table can break: the stock module, and nothing else");
