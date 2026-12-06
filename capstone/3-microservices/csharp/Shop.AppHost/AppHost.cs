// The Aspire AppHost: one place that says what the system is made of and how the parts connect.
// `aspire run` reads this, starts Postgres and RabbitMQ in containers, starts the three services, hands each one
// the addresses and connection strings it was given here, and opens a dashboard with logs and traces.
//
// It describes the system so you can run all of it on a laptop with one command. What each call
// below does, what Aspire hands each service, and how this compares with Docker Compose are
// explained in capstone/docs/how-it-runs.md, section 4.
var builder = DistributedApplication.CreateBuilder(args);

// One Postgres server with three databases. Each service is given only its own.
// Other scenario: in a real deployment these are three servers, so that one being slow, down or
// resized is invisible to the other two.
var postgres = builder.AddPostgres("postgres").WithImageTag("19");
var ordersDb = postgres.AddDatabase("ordersdb");
var stockDb = postgres.AddDatabase("stockdb");
var paymentsDb = postgres.AddDatabase("paymentsdb");

// RabbitMQ, the message broker, with its web screen switched on. Payments publishes to it and the
// storefront reads from it. Stock is not given a reference, so it cannot reach the broker at all.
var broker = builder.AddRabbitMQ("broker").WithManagementPlugin();

var stock = builder.AddDotnetProject("stock", "../Shop.Stock/Shop.Stock.csproj")
    .WithReference(stockDb)
    .WaitFor(stockDb)
    .WithHttpHealthCheck("/health");

var payments = builder.AddDotnetProject("payments", "../Shop.Payments/Shop.Payments.csproj")
    .WithReference(paymentsDb)
    .WithReference(broker)
    .WaitFor(paymentsDb)
    .WaitFor(broker)
    .WithHttpHealthCheck("/health");

// The storefront is the only one that is told where the other two are. WithReference is what makes
// "http://stock" and "http://payments" resolve inside it.
builder.AddDotnetProject("storefront", "../Shop.Storefront/Shop.Storefront.csproj")
    .WithReference(ordersDb)
    .WithReference(broker)
    .WithReference(stock)
    .WithReference(payments)
    .WaitFor(ordersDb)
    .WaitFor(broker)
    .WaitFor(stock)
    .WaitFor(payments)
    .WithHttpHealthCheck("/health");

builder.Build().Run();
