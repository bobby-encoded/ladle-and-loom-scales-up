# How the capstone runs, on a laptop and for real

Build 3 is three services, a database and a message broker. Starting five things in the right order, each knowing
where the others are, is a problem of its own. This guide explains the tools the capstone uses for it (Docker,
Docker Compose and Aspire), what each one needed in the code, and how the same pieces run once they leave your
machine.

Sections 1 to 6 describe things that were run and checked in this repo. Sections 7 and 8, about deploying, are a map
and were not run.

## 1. The problem

To run build 3 by hand you would:

1. Install Postgres and create three databases.
2. Install RabbitMQ.
3. Start the stock service, the payments service and the storefront, each in its own terminal.
4. Tell each one the address and password of everything it talks to.
5. Do it in an order where nothing starts before the thing it depends on.

Then a colleague does the same on a different machine with different versions, and it doesn't work. Every tool below
exists to replace that list with one command that behaves the same everywhere.

## 2. Containers and images

Docker's documentation describes a container as ["an ordinary process on your computer ... that runs in
isolation"](https://docs.docker.com/get-started/docker-overview/), and an image as "a package of everything a
container needs to start".

In plain terms:

- An **image** is a frozen copy of a small machine: an operating system layer, a language runtime, your
  dependencies and your code. It never changes once built.
- A **container** is one running copy of an image.

That is why "it works on my machine" stops being a problem. You ship the machine.

A `Dockerfile` is the recipe for an image. This is the one for the stock service
([`python/stock-service/Dockerfile`](../3-microservices/python/stock-service/Dockerfile)):

```dockerfile
FROM python:3.15-slim
COPY --from=ghcr.io/astral-sh/uv:0.13.13 /uv /usr/local/bin/uv
WORKDIR /service

COPY pyproject.toml .
RUN uv pip install --system --no-cache -r pyproject.toml
COPY app app

USER 1000
EXPOSE 8000
CMD ["uvicorn", "app.main:app", "--host", "0.0.0.0", "--port", "8000"]
```

Three things in it are worth copying into any Dockerfile you write.

- **Dependencies are copied and installed before the code.** Docker reuses each step until its input changes. Your
  code changes many times a day and your dependencies rarely, so most rebuilds skip the slow step.
- **`USER 1000`.** The service does not run as root inside its container.
- **Nothing about where the database is.** The image holds code only. Addresses and passwords arrive when the
  container starts (section 6). That is what lets one image run on a laptop and in the cloud.

Each of the three services has its own Dockerfile and becomes its own image. That is the practical meaning of "a
separate service": it can be built, tested, shipped and restarted without the other two.

## 3. Docker Compose

Docker's documentation calls Compose ["a tool for defining and running multi-container
applications"](https://docs.docker.com/compose/). One file lists the containers, and one command starts them.

The capstone's file is [`python/docker-compose.yml`](../3-microservices/python/docker-compose.yml). The storefront's
entry shows every idea in it:

```yaml
  storefront:
    build: ./storefront
    depends_on:
      db: { condition: service_healthy }
      broker: { condition: service_healthy }
    environment:
      DATABASE_URL: postgresql://loom:local-lab-only@db:5432/orders_db
      BROKER_URL: amqp://loom:local-lab-only@broker:5672
      STOCK_URL: http://stock:8000
      PAYMENTS_URL: http://payments:8000
    ports: ["127.0.0.1:55450:8000"]
```

| Line | What it does |
|---|---|
| `build: ./storefront` | Build the image from the Dockerfile in that folder |
| `depends_on ... service_healthy` | Don't start until the database and the broker say they're ready. "Started" is not enough: a database takes a few seconds before it accepts connections |
| `environment` | Hand the container its settings. This is the only place that knows the addresses |
| `http://stock:8000` | Inside a Compose network, a service's name is its address. Nothing says `localhost` |
| `ports: ["127.0.0.1:55450:8000"]` | Make the container's port 8000 reachable as 55450, from your machine only (`127.0.0.1`), not from the network |

Readiness comes from a `healthcheck` on each service, which calls its `/health` route. That route answers for the
process alone and does not query the database, for the reasons in [chapter 28](../../28-is-that-server-dead-or-just-slow/).

Compose works for any language, which is why the Python build uses it. Its limits are what it leaves to you: every
address and password is typed by hand, and it shows you logs and nothing more.

## 4. Aspire

Aspire is Microsoft's tool for the same problem, and the C# build uses it. Its documentation describes it as ["a
code-first way to define services, databases, containers, and dependencies together in one place"](https://aspire.dev/).

The difference from Compose is the phrase "code-first". You describe the system in a small C# program, and Aspire
works out the addresses, the passwords and the start order from it.

### The AppHost

That program is [`Shop.AppHost/AppHost.cs`](../3-microservices/csharp/Shop.AppHost/AppHost.cs). Its important lines
(trimmed):

```csharp
var postgres = builder.AddPostgres("postgres").WithImageTag("19");
var ordersDb = postgres.AddDatabase("ordersdb");
var broker = builder.AddRabbitMQ("broker").WithManagementPlugin();

var stock = builder.AddDotnetProject("stock", "../Shop.Stock/Shop.Stock.csproj")
    .WithReference(stockDb)
    .WaitFor(stockDb)
    .WithHttpHealthCheck("/health");

builder.AddDotnetProject("storefront", "../Shop.Storefront/Shop.Storefront.csproj")
    .WithReference(ordersDb)
    .WithReference(broker)
    .WithReference(stock)
    .WithReference(payments)
    .WaitFor(stock);
```

| Call | What it does | The Compose line it replaces |
|---|---|---|
| `AddPostgres`, `AddRabbitMQ` | Runs that software in a container, and invents a password | A whole `services:` entry with an image and a password you typed |
| `AddDatabase` | Creates a database on that server | An init script |
| `AddDotnetProject` | Runs one of your projects as a process | `build:` |
| `WithReference(x)` | Gives this project the address of `x`, and nothing else | A line under `environment:` |
| `WaitFor(x)` | Don't start until `x` is ready | `depends_on ... service_healthy` |

`WithReference` is the line to understand. The stock service is given its database and nothing else, so it cannot
reach the broker or the other databases: it was never told where they are. The wiring diagram of the system is in
the code, and it is enforced.

Aspire still uses containers. Postgres and RabbitMQ run in Docker exactly as they do under Compose. Your own three
projects run as ordinary processes, which is why starting and debugging them is quick.

### What Aspire hands each service

This is the storefront's environment when Aspire starts it, read from the running process (passwords removed):

```
ConnectionStrings__ordersdb=Host=localhost;Port=53278;Username=postgres;Password=***;Database=ordersdb
ConnectionStrings__broker=amqp://guest:***@localhost:53280
services__stock__http__0=http://localhost:55451
services__payments__http__0=http://localhost:55452
OTEL_EXPORTER_OTLP_ENDPOINT=http://localhost:19278
OTEL_SERVICE_NAME=storefront
```

Four kinds of setting, one for each `WithReference` and one for the dashboard:

- **Connection strings** for the database and the broker. The ports and passwords are different on every run. You
  never see them, which is the point.
- **Service addresses**, one per service the storefront was given a reference to.
- **Where to send traces**, so the dashboard can show them.

They are ordinary environment variables. Aspire has no special channel into your code.

### What a service needs in its code

Very little, and all of it is in two places. First, each service's `Program.cs`
([`Shop.Stock/Program.cs`](../3-microservices/csharp/Shop.Stock/Program.cs)):

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services.AddSingleton<Db>();

var app = builder.Build();
app.MapDefaultEndpoints();
```

| Line | Why it's there |
|---|---|
| `builder.AddServiceDefaults()` | Turns on service discovery, tracing and health checks. Defined in the shared project below |
| `app.MapDefaultEndpoints()` | Adds the `/health` route that `WithHttpHealthCheck("/health")` in the AppHost calls |

Second, the code reads its settings **by name**, never by address:

```csharp
// Db.cs: the name matches AddDatabase("stockdb") in the AppHost
NpgsqlDataSource.Create(configuration.GetConnectionString("stockdb")!);

// Shop.Storefront/Program.cs: the name matches AddDotnetProject("stock", ...)
builder.Services.AddHttpClient("stock", client => client.BaseAddress = new("http://stock"));
```

`GetConnectionString("stockdb")` finds the `ConnectionStrings__stockdb` variable. `http://stock` is not a real
address: service discovery replaces it with the value of `services__stock__http__0`. The names are the contract
between the AppHost and the services.

### The shared project

[`Shop.ServiceDefaults/Extensions.cs`](../3-microservices/csharp/Shop.ServiceDefaults/Extensions.cs) is where
`AddServiceDefaults` lives. Aspire's template generates this file, and the capstone's copy is cut down to four jobs:

| Job | The line |
|---|---|
| Make `http://stock` resolve | `AddServiceDiscovery()` and `ConfigureHttpClientDefaults(http => http.AddServiceDiscovery())` |
| Send traces when someone is listening | `AddOpenTelemetry()` with `UseOtlpExporter()`, only if `OTEL_EXPORTER_OTLP_ENDPOINT` is set |
| Answer a health check | `AddHealthChecks()` and `MapHealthChecks("/health")` |
| Speak the same JSON as the Python services | The snake_case naming policy |

One thing was left out on purpose. The generated file also switches on automatic retries for every outgoing call.
Retries have consequences ([chapter 21](../../21-retrying-made-it-worse/)), so in this build they are a decision you
make, and the saga makes none.

### Running without Aspire

Because the settings are ordinary configuration, a service also runs by itself. Each project has an
`appsettings.json` with fallback values that point at the Compose database:

```json
"ConnectionStrings": { "stockdb": "Host=localhost;Port=55440;...;Database=stock_db" },
"Services": { "stock": { "http": [ "http://localhost:55451" ] } }
```

`dotnet run --project Shop.Stock` uses those. Under Aspire, the environment variables win. The code is the same
either way. With no broker address configured, the relay and the consumer simply don't start, which is how the tests
run without RabbitMQ.

### What you get for it

Run `aspire run`, then the day, and open the dashboard. Every checkout is one trace across the services. These
counts were read from a run of the day:

| Request | Spans | Why |
|---|---|---|
| A successful checkout | 7 | The request, three outgoing calls, and the three services handling them |
| A sold-out checkout | 3 | The request, one call to stock, and stock's answer. The card is never touched |
| The sales report | 1 | It reads its own table and calls nobody |

You wrote no tracing code for that. `AddServiceDefaults` and one environment variable did it.

## 5. Compose and Aspire, side by side

| | Docker Compose | Aspire |
|---|---|---|
| You describe the system in | YAML | A C# program |
| Works for | Any language | Any language, and best with .NET projects |
| Addresses and passwords | You type them | Generated and handed over |
| Your own services run as | Containers | Processes (their dependencies run as containers) |
| Start order | `depends_on` with health checks | `WaitFor` |
| What it shows you | Logs | A dashboard with logs, traces and the state of each part |
| A mistake in the wiring shows up | When a container fails to start | Partly at compile time: a mistyped variable in the AppHost doesn't build. A mistyped name in a string is still found at run time |

They are not rivals. Aspire's documentation lists Docker Compose as one of its deployment targets: with an extra
package, ["Aspire generates Docker Compose files"](https://aspire.dev/deployment/docker-compose/) from the AppHost.
The capstone doesn't do that. It keeps a hand-written Compose file for Python and an AppHost for C# so that you can
read both.

Which to choose? On a .NET team, Aspire: it removes the typing and gives you the dashboard. In a mixed team, or to
understand what is underneath, Compose. Knowing Compose is worth it either way, because the ideas in it (images,
names as addresses, settings from outside) are what every platform is built on.

## 6. The one idea that makes it portable

Look back at both setups. In neither one does the code contain an address or a password.

| The service needs | Under Compose | Under Aspire | Run alone |
|---|---|---|---|
| Its database | `DATABASE_URL` | `ConnectionStrings__stockdb` | `appsettings.json` |
| The broker | `BROKER_URL` | `ConnectionStrings__broker` | not set, so not used |
| Another service | `STOCK_URL` | `services__stock__http__0` | `appsettings.json` |

**The code reads its settings from outside, and something else supplies them.** That is the whole trick, and it is
why the next section is short. A cloud platform is one more "something else".

## 7. From a laptop to a real deployment

*This section is a map. None of it was run.*

What moves to the cloud is the image from section 2, unchanged. What changes is who supplies the settings and who
keeps the containers running.

| On your laptop | In a real deployment | Does the code change? |
|---|---|---|
| `docker compose up` or `aspire run` starts the processes | A platform starts them and restarts them when they die | No |
| A Postgres container | A managed database | No. A different connection string arrives |
| A RabbitMQ container | A managed broker, such as Azure Service Bus | The relay and the consumer use a different client library. The rest doesn't change |
| Passwords in a file | A secret store, and identities in place of passwords | No |
| Names in a Compose network | The platform's own service discovery | No |
| The Aspire dashboard | A hosted monitoring service receiving the same traces | No. `OTEL_EXPORTER_OTLP_ENDPOINT` points somewhere else |

Two common places to run the containers on Azure:

- **Container Apps.** Microsoft describes it as ["a serverless platform for running containerized applications
  without managing the underlying infrastructure"](https://learn.microsoft.com/en-us/azure/container-apps/overview).
  Each of the three services becomes one container app. This is the closest match to build 3.
- **App Service.** ["A platform that lets you run web applications, mobile back ends, and RESTful
  APIs"](https://learn.microsoft.com/en-us/azure/app-service/overview). It runs code directly, or a container: the
  same page says a containerized app can be deployed "as a custom container". It suits a single web app or API, such
  as build 1 or build 2.

So a web app, an API and a container app are the same thing underneath: your process, started by a platform, given
its settings from outside. The capstone's services would run on any of them.

Aspire reaches into this too. Its documentation describes `aspire publish` as turning the AppHost into ["Docker
Compose files, Kubernetes manifests, Bicep templates, and
more"](https://aspire.dev/deployment/), and `aspire deploy` as carrying out the deployment. Its documented targets
include Azure Container Apps, Azure App Service, Kubernetes and Docker Compose. The AppHost you wrote to run locally
is the starting point for the deployed system.

Before any of that, the capstone would need the things it leaves out: logins, versioned database migrations, the
saga recovery job, and a staged rollout ([chapter 30](../../30-keeping-a-bad-deploy-to-one-corner/)). And put a
spending limit on the subscription first.

## 8. Azure Functions are different

*This section is also a map and was not run.*

Everything so far has one shape: a process that starts, listens, and stays running. Azure Functions has another.
Microsoft's documentation says simply that ["triggers cause a function to
run"](https://learn.microsoft.com/en-us/azure/azure-functions/functions-triggers-bindings), and that a function "must
have exactly one trigger".

You don't write a program that listens. You write a function, say what should wake it (an HTTP request, a message on
a queue, a timer), and the platform does the listening, starts your code when there is work, and may stop it when
there isn't.

Here is how the capstone's pieces would map:

| In build 3 | As a function | What changes |
|---|---|---|
| An HTTP route, such as `/reserve` | A function with an HTTP trigger | Little. The body of the handler is the same |
| The storefront's consumer loop | A function with a Service Bus trigger | The loop disappears. The platform receives the message, calls your function, and acknowledges or dead-letters it for you |
| The outbox relay's polling loop | A function with a timer trigger | The loop disappears. The platform calls your function on a schedule |
| The saga | Harder | A saga is several steps with waiting in between, and a plain function is meant to be short |

What you gain: nothing runs, and usually nothing is billed, while there is no work. What you give up:

- **No background loops.** The relay and the consumer in build 3 are loops that run for the life of the process. A
  function has no such life. Each becomes a trigger.
- **Slow first calls.** A function that has been idle may take a moment to start.
- **Less control.** The platform decides how many copies run, and when. Chapter 17's ordering and chapter 16's
  idempotency matter more, because several copies of your function may handle messages at once.
- **Harder local runs.** You need the Functions tools to run one on a laptop. Aspire's documentation describes
  adding a Functions project to an AppHost, which helps.

The rules from the chapters do not change. A function that takes payment still needs an idempotency key. A function
that reads events still has to cope with a repeat and with a message it can't read. The platform takes over the
plumbing, and the decisions stay yours.

A sensible way to think about it: services that are always busy (the storefront, stock during a sale) suit
containers. Work that arrives in bursts and can wait a moment (sending emails, building a report, the relay) suits
functions.

## 9. What was added to the code, file by file

For the Python build:

| File | What it's for |
|---|---|
| `<service>/Dockerfile` | The recipe for that service's image |
| `<service>/.dockerignore` | Keeps tests and local files out of the image |
| `python/docker-compose.yml` | Lists the database, the broker and the three services, and wires them together |
| `app/db.py`, `app/services.py` | Read `DATABASE_URL`, `STOCK_URL` and `PAYMENTS_URL` from the environment, with local fallbacks |
| `app/broker.py` (payments), `app/payment_events/consumer.py` (storefront) | Read `BROKER_URL`. With none set, the broker is not used |
| `app/main.py`: the `/health` route | What Compose's health check calls |
| `app/main.py`: the `lifespan` function | Starts the relay or the consumer when the service starts, and only if a broker is configured |

For the C# build:

| File | What it's for |
|---|---|
| `Shop.AppHost/AppHost.cs` | Describes the system: what exists, and what may talk to what |
| `Shop.AppHost/Shop.AppHost.csproj` | An ordinary project plus the `Aspire.Hosting.*` packages |
| `aspire.config.json` | Tells the `aspire` command which project is the AppHost |
| `Shop.ServiceDefaults/Extensions.cs` | Service discovery, tracing, health checks and JSON naming, shared by all three services |
| Each `Program.cs`: `AddServiceDefaults()` and `MapDefaultEndpoints()` | Switches those on for that service |
| Each `Program.cs`: `AddHostedService<...>()` | Starts the relay or the consumer with the service |
| Each `Db.cs`: `GetConnectionString("...")` | Reads the database by name |
| `Shop.Storefront/Program.cs`: `AddHttpClient("stock", ...)` | Reaches the other services by name |
| Each `appsettings.json` | Fallback settings, so a service also runs without Aspire |
| Each `Properties/launchSettings.json` | Fixes the service's port, with or without Aspire |

And for both: [`ci.sh`](../ci.sh), which starts everything with each tool and checks the result.

## Where to read more

- Docker: [What is a container?](https://docs.docker.com/get-started/docker-overview/) and
  [Docker Compose](https://docs.docker.com/compose/)
- Aspire: [aspire.dev](https://aspire.dev/), its [deployment overview](https://aspire.dev/deployment/) and its
  [Docker Compose target](https://aspire.dev/deployment/docker-compose/)
- Azure: [Container Apps](https://learn.microsoft.com/en-us/azure/container-apps/overview),
  [App Service](https://learn.microsoft.com/en-us/azure/app-service/overview) and
  [Functions triggers and bindings](https://learn.microsoft.com/en-us/azure/azure-functions/functions-triggers-bindings)
