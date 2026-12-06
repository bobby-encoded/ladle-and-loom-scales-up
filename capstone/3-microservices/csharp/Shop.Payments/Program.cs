// The payments service. It owns payments, and publishes what happened to them from an outbox.
//
//   <Feature>/     one folder per feature (a vertical slice)
//   Db.cs          the connection to this service's own database
//
// Run it alone:  dotnet run --project Shop.Payments
using Shop.Payments;
using Shop.Payments.Admin;
using Shop.Payments.Authorize;
using Shop.Payments.Capture;
using Shop.Payments.Events;
using Shop.Payments.OutboxRelay;
using Shop.Payments.Status;

var builder = WebApplication.CreateBuilder(args);
// Service discovery, tracing and the /health route: the two lines Aspire needs from a service.
// See capstone/docs/how-it-runs.md, "What a service needs in its code".
builder.AddServiceDefaults();
builder.Services.AddSingleton<Db>();
builder.Services.AddSingleton<Broker>();
// The relay runs for as long as the service does.
builder.Services.AddHostedService<Relay>();

var app = builder.Build();
// A switch for the demo, so the day can include "payments is unreachable". See Admin/DemoSwitches.cs.
app.Use(async (context, next) =>
{
    var open = context.Request.Path.StartsWithSegments("/admin") || context.Request.Path.StartsWithSegments("/health");
    if (DemoSwitches.Down && !open) context.Response.StatusCode = 503;
    else await next();
});
app.MapDefaultEndpoints();
AuthorizePayment.Map(app);
CapturePayment.Map(app);
PaymentStatus.Map(app);
OutboxEvents.Map(app);
DemoSwitches.Map(app);
app.Run();
