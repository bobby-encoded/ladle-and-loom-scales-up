// The stock service. It owns stock and reservations, and nothing else.
//
//   <Feature>/     one folder per feature (a vertical slice): the route, its rules, its SQL
//   Db.cs          the connection to this service's own database
//
// Run it alone:  dotnet run --project Shop.Stock      (needs the capstone's docker compose database)
using Shop.Stock;
using Shop.Stock.Admin;
using Shop.Stock.Levels;
using Shop.Stock.Release;
using Shop.Stock.Reserve;

var builder = WebApplication.CreateBuilder(args);
// Service discovery, tracing and the /health route: the two lines Aspire needs from a service.
// See capstone/docs/how-it-runs.md, "What a service needs in its code".
builder.AddServiceDefaults();
builder.Services.AddSingleton<Db>();

var app = builder.Build();
app.MapDefaultEndpoints();
ReserveStock.Map(app);
ReleaseStock.Map(app);
StockLevels.Map(app);
ResetStock.Map(app);
app.Run();
