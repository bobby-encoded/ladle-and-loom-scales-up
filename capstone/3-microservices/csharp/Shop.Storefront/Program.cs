// The storefront. It owns orders, the catalogue, the saga log and the read models.
//
//   Checkout/        the saga: the steps of a checkout, their undo, and the log
//   OrderPage/       one order, stitched together from the services that own the pieces
//   PaymentEvents/   this service's queue on the broker: payment events in, read model updated
//   SalesReport/     the read model, and the report that reads it
//   Services.cs      the only file that knows how to reach the other services
//
// Run it alone:  dotnet run --project Shop.Storefront
using Shop.Storefront;
using Shop.Storefront.Admin;
using Shop.Storefront.Checkout;
using Shop.Storefront.OrderPage;
using Shop.Storefront.PaymentEvents;
using Shop.Storefront.SalesReport;

var builder = WebApplication.CreateBuilder(args);
// Service discovery, tracing and the /health route: the two lines Aspire needs from a service.
// See capstone/docs/how-it-runs.md, "What a service needs in its code".
builder.AddServiceDefaults();
builder.Services.AddSingleton<Db>();
// Every network call gets a timeout. The names "stock" and "payments" are resolved by service
// discovery: from Aspire when it starts us, or from appsettings.json when we run alone.
builder.Services.AddHttpClient("stock", client => { client.BaseAddress = new("http://stock"); client.Timeout = TimeSpan.FromSeconds(2); });
builder.Services.AddHttpClient("payments", client => { client.BaseAddress = new("http://payments"); client.Timeout = TimeSpan.FromSeconds(2); });
builder.Services.AddScoped<IServices, Services>();
// The consumer runs for as long as the service does.
builder.Services.AddSingleton<Consumer>();
builder.Services.AddHostedService(services => services.GetRequiredService<Consumer>());

var app = builder.Build();
app.MapDefaultEndpoints();
PlaceOrder.Map(app);
ShowOrder.Map(app);
WeeklySales.Map(app);
ResetStorefront.Map(app);
app.Run();
