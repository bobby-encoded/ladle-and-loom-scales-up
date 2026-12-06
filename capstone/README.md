# Capstone · One shop, built three ways

## The idea

The chapters each fix one problem in a small simulation. The capstone puts the pieces together in three working
builds of the same shop, against a real Postgres database:

1. **Simple:** one file, one database, one transaction per checkout.
2. **Modular monolith:** one app and one database, laid out as modules with feature folders inside them.
3. **Microservices:** three services, each its own project, its own database and its own process.

All three run the same scripted day: two sales, a sold-out attempt, a declined card, an order page and a sales
report. The business result is identical in all three. What changes is the machinery, and how the code is arranged
on disk. Read them in order.

Unlike the chapter code, these files carry comments. They explain why a line is there and what would go wrong in
other situations.

New to Docker, Docker Compose or Aspire? Read [how it runs](docs/how-it-runs.md) first. It explains what each tool
does, what it needed in the code, and how the same pieces run once they leave your machine.

## The same day, three times

Every build prints this, word for word:

```
  3141  maya buys a pour-over set      -> confirmed
  2718  leo buys the last linen throw  -> confirmed
  2719  maya wants a linen throw too   -> sold out, not charged
  2720  leo's card is declined         -> card declined, nothing reserved

  order page    order 3141: maya, Ceramic pour-over set, $64.50, order confirmed, payment captured
  sales report  2 orders paid, $183.50
  stock         LL-LINEN-THROW 0, LL-OAK-LADLE 5, LL-POUR-SET 2
  orders        2 confirmed
```

Then each build adds what only it can show. The full expected output of each is in [`expected/`](expected/).

## What each build costs

| | 1. Simple | 2. Modular monolith | 3. Microservices |
|---|---|---|---|
| Network calls in one checkout | 0 | 0 | 3 |
| Databases | 1 | 1 | 3 |
| Things to deploy | 1 | 1 | 3 |
| Checkout is one transaction | yes | yes | no: a saga |
| A change to the stock table can break | any query in the app | the stock module only | the stock service only |
| If the payments code hangs | the whole app hangs with it | the whole app hangs with it | checkout stops; pages and reports carry on |
| How it starts | one command | one command | Docker Compose (Python) or Aspire (C#) |
| Message broker | none | none | RabbitMQ |

## Two ways to cut code, and which is which

The builds use two ideas that are easy to mix up.

**Modules** are the big cut. A module is a part of the business with its own data and its own words: stock,
payments, ordering ([chapter 12](../12-where-do-we-cut/)). Other modules may only use its interface.

**Vertical slices** are how the code is arranged *inside* a module or a service: one folder per feature, holding
everything that feature needs. The usual alternative is layers (a folder of controllers, a folder of services, a
folder of repositories), where one feature is spread across three places and one change touches all three.

```
  by layer                              by feature (vertical slices)

  controllers/                          checkout/        the route, the steps, the SQL
    checkout, order_page, report        order_page/
  services/                             sales_report/
    checkout, order_page, report
  repositories/                         a change to checkout touches one folder
    orders, payments
```

Build 2 has both: modules at the top, slices inside each. Build 3 has services at the top, slices inside each.

The shop is small, so several slices are one short file. That is fine. A slice earns its folder by being a feature,
and it doesn't need padding.

## Setup

You need Docker, Python 3.15 with uv, and the .NET 11 SDK (see the main README). For build 3 in C# you also need the
Aspire CLI:

```bash
dotnet tool install -g Aspire.Cli
```

Start the database, which every build uses:

```bash
cd capstone
docker compose up -d --wait          # one Postgres, on port 55440
```

When you're done: `docker compose down -v`.

## Build 1: simple

```
1-simple/
  shop.py       Shop.cs
```

```bash
cd 1-simple
uv run shop.py
dotnet run Shop.cs
```

One file, four tables, and a checkout that is a single database transaction. If the stock runs out or the card is
declined, the database undoes everything. The order page is one `JOIN`.

It stays one file on purpose. This is all a small shop needs, and everything build 3 does by hand, this build gets
for free from the database.

What to notice:
- The stock is taken with one statement that also refuses to go below zero ([chapter 7](../07-two-correct-updates-one-lost/)).
- The card is charged inside the transaction. A slow card provider holds the stock row locked for everyone.
- Any function can read any table. Nothing stops the next change from depending on the shape of `stock`.

## Build 2: modular monolith

```
2-modular-monolith/
  python/
    shop/
      ordering/
        api.py                    the module's interface: the only file other modules may import
        checkout/                 a slice
        order_page/
      stock/
        api.py
        storage.py                private to the module
        reserve/  levels/  count_per_region/
      payments/  catalogue/  reporting/
      platform/                   the little that everything shares
    tests/
  csharp/
    Shop.Ordering/                one project per module
      OrderingApi.cs              its only public type
      Checkout/  OrderPage/       slices, all internal
    Shop.Stock/  Shop.Payments/  Shop.Catalogue/  Shop.Reporting/
    Shop.Platform/
    Shop.Host/                    starts the app and runs the day
    Shop.Tests/
```

```bash
cd 2-modular-monolith/python
uv run python -m shop
uv run pytest

cd ../csharp
dotnet run --project Shop.Host
dotnet test
```

Still one app, one database, and one transaction per checkout. What changes is who may touch what, and there are
three separate guards:

| Guard | Python | C# |
|---|---|---|
| The database | Each module has its own schema and role. A query into another module's tables is refused | The same |
| The build | `tests/test_boundaries.py` reads every import and fails if a module reaches past another's `api.py` | Slices are `internal`, so reaching into another module doesn't compile |
| The layout | One folder per module | One project per module, with explicit references |

After the shared day it shows two more things:

```
  the old cart code reads the stock table from the ordering module -> refused by the database (42501)
  stock is now counted per region; code edited: the stock module only
  2721  maya buys an oak ladle after   -> confirmed
```

The second line is chapter 12's incident, replayed. The stock table changes shape while the program is running, and
checkout goes on working, because nothing outside the stock module ever knew the shape.

What to notice:
- There are no foreign keys between modules. Each would have to be removed before a module could leave.
- The order page is three function calls where build 1 had a `JOIN`. In one process that costs almost nothing.
- `platform/` is tiny, and should stay that way. A shared folder that grows is how the tangle comes back.

## Build 3: microservices

```
3-microservices/
  day.py                          the scripted day: an HTTP client, nothing more
  python/
    docker-compose.yml            starts the database and the three services
    storefront/
      Dockerfile
      app/
        checkout/                 the saga: steps, undo, log
        order_page/
        payment_events/           this service's queue on the broker
        sales_report/             the read model and the report
        services.py               the only file that knows where the other services are
      tests/
    stock-service/                slices: reserve, release, levels
    payments-service/             slices: authorize, capture, status, outbox_relay
  csharp/
    Shop.AppHost/                 Aspire: what the system is made of and how it connects
    Shop.ServiceDefaults/         plumbing every service shares: discovery, traces, health
    Shop.Storefront/  Shop.Stock/  Shop.Payments/
    Shop.Day/                     the scripted day, in C#
    Shop.Tests/
```

Each service is its own project, with its own database and its own process. Four things that were free in build 1
are built by hand:

| Build 1 had | Build 3 needs | Chapter |
|---|---|---|
| One transaction | A saga: steps, a log, and an undo for each step | [15](../15-one-order-three-services/) |
| "It ran once" | An idempotency key on every call that changes something | [16](../16-charged-twice-for-one-linen-throw/) |
| Save, then tell others | An outbox written in the same transaction | [18](../18-saved-the-order-lost-the-event/) |
| One `JOIN` for a report | A read model fed by events | [14](../14-one-page-three-services/) |
| A function call to tell another module | A message broker, a queue per reader, and a dead-letter queue | [16](../16-charged-twice-for-one-linen-throw/) to [20](../20-one-bad-message/) |

### Python: Docker Compose

```bash
cd 3-microservices/python
docker compose up -d --build --wait      # the database, the broker and three containers
cd ..
python3 day.py
```

Each service has a `Dockerfile` and is built into its own image. Inside the Compose network the services find each
other by name (`http://stock:8000`), which the storefront is given in an environment variable.

To test one service by itself, with nothing else running but the database:

```bash
cd 3-microservices/python/stock-service
uv run pytest
```

### C#: Aspire

```bash
cd 3-microservices/csharp
aspire run                               # Postgres, RabbitMQ, three services and a dashboard
dotnet run --project Shop.Day            # in a second terminal
dotnet test --project Shop.Tests
```

`Shop.AppHost/AppHost.cs` describes the system: a Postgres server with three databases, a RabbitMQ broker, three
projects, and which one may talk to which. `aspire run` starts all of it and prints the address of a dashboard.

The dashboard is worth opening after running the day. Under Traces, each checkout is one line, and the number of
spans tells the story before you click anything. Measured on a run of the day:

| Request | Spans | Why |
|---|---|---|
| A successful checkout | 7 | The request, three outgoing calls, and the three services handling them |
| A sold-out checkout | 3 | The request, one call to stock, and stock's answer. The card is never touched |
| The sales report | 1 | It reads its own table and calls nobody |

Aspire gets the whole system running on a laptop with one command. [How it runs](docs/how-it-runs.md) walks
through the AppHost line by line, shows what Aspire hands each service, and compares it with Docker Compose.

### The message broker

Payment events travel through RabbitMQ, an open-source broker that runs in one container.

```
  payments service                         RabbitMQ                          storefront

  capture: save the payment
  and the event, one transaction
            │
     outbox relay ── publish ──► exchange: payments.events
                                      │
                                      └──► queue: storefront.sales-report ── consume ──► sales read model
                                                   │ rejected                            (ack after applying)
                                                   ▼
                                           queue: storefront.sales-report.dead
```

- **Payments publishes and doesn't know who reads.** It sends to an exchange. Each reader has its own queue bound to
  that exchange and gets its own copy.
- **The relay marks a row as published only after the broker confirms it.** A crash in between sends the event again,
  so delivery is at least once.
- **The storefront acknowledges only after applying.** A repeat is harmless because the read model keeps the highest
  version.
- **A message that can never be read is dead-lettered.** It moves to a second queue and the messages behind it carry
  on.

With the Python build, open http://localhost:55473 (user `loom`, password `local-lab-only`) and look at Queues while
the day runs. With Aspire, the broker's screen is linked from the dashboard.

The same shape exists on every cloud. Only the names change:

| Idea | RabbitMQ (here) | Azure | AWS |
|---|---|---|---|
| Publish an event to many readers | Exchange | Service Bus topic | SNS topic |
| Each reader's own queue | A queue bound to the exchange | A subscription on the topic | An SQS queue subscribed to the topic |
| Set aside a message that can't be handled | Dead-letter exchange and queue | Dead-letter subqueue, built in | A redrive policy to a dead-letter queue |
| Keep one order's messages in order | One consumer per queue | Sessions | A FIFO queue with a message group |

This build uses the plain client libraries (`pika` and `RabbitMQ.Client`) so that the exchange, the queue and the
acknowledgement are all visible in the code. Many .NET teams put a library such as MassTransit or Wolverine on top.
Check the licence before choosing one: when this was written, MassTransit's current version required a paid licence
and Wolverine was MIT-licensed.

### What build 3 shows

After the shared day:

```
  payment events through the broker: 2 published, 2 applied to the sales report
  a message the storefront can't read arrives -> dead-lettered: 1 | sales report: 2 orders paid, $183.50
  order 3141's payment is sent again with the same key -> payment rows for that order: 1
  the payments service goes down
  2721  maya buys an oak ladle         -> payments unavailable: stock released, order cancelled
  order page    order 3141: maya, Ceramic pour-over set, $64.50, order confirmed, payment status unavailable right now
  sales report  2 orders paid, $183.50 (from the read model, no call to payments)
  stock         LL-LINEN-THROW 0, LL-OAK-LADLE 5, LL-POUR-SET 2
```

Both payment events reached the sales report through the broker. An unreadable message was set aside and the report
was unaffected. A repeated payment request does nothing. With payments down, the saga gives the ladle back, the order page still
loads without its payment line, and the sales report still answers, because it reads its own copy.

The Python and C# services offer the same HTTP interface, so either day script works against either set of
services.

## Tests

| Where | What it checks | Needs |
|---|---|---|
| Build 2, Python (6) and C# (5) | The day's results, the database refusing a cross-module read, and the import check | The database |
| Stock service (5) | Reserving, a repeated reserve, sold out, release once and twice | The database |
| Payments service (6) | A declined card, the same key twice, one event per capture, the off switch, and the relay marking a row only after the broker took it | The database |
| Storefront, Python (8) and C# (7) | The saga's decisions with stand-ins for the other services, the read model's version check, and what the consumer does with a good and a bad message | The database |

Each service's tests run with no other service started, and without the broker. That is the test of whether it really is a separate
service.

## The pipeline, on your own machine

```bash
./ci.sh
```

`ci.sh` does what a hosted pipeline does, in the order one should:

1. Fast tests first, with nothing running but the database.
2. Build each service's image, which proves it can be packaged by itself.
3. Start everything, the broker included: Docker Compose for Python, Aspire for C#.
4. Run the day and compare its output with [`expected/`](expected/).

It stops at the first failure and always tears down what it started. Everything in it has been run.

## From here to a real deployment

This part is a map, and none of it has been run. The capstone stays on your machine on purpose. The longer
version, including how Azure Functions differ, is in [how it runs](docs/how-it-runs.md).

**The pipeline.** A hosted pipeline is `ci.sh` on someone else's computer, triggered by a push. The file is short
because the steps live in the script:

```yaml
# .github/workflows/ci.yml  (a sketch, not run)
on: [push]
jobs:
  ci:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-dotnet@v4
        with: { dotnet-version: "10.0.x" }
      - uses: astral-sh/setup-uv@v6
      - run: dotnet tool install -g Aspire.Cli
      - run: ./capstone/ci.sh
```

A real one adds two stages after the checks pass: push each image to a registry, tagged with the commit, and deploy
that exact tag. The image that was tested is the image that ships. Nothing is rebuilt in between.

**Where each piece would live on Azure.** One reasonable mapping:

| Here | On Azure | What changes |
|---|---|---|
| Three containers | Container Apps, one app per service | Each scales and restarts by itself |
| One Postgres, three databases | Azure Database for PostgreSQL, a server per service | A slow stock database no longer touches payments |
| `local-lab-only` passwords | Managed identities, with secrets in Key Vault | No password in any file |
| Service names in Compose or Aspire | Container Apps' built-in service discovery | The code doesn't change |
| The Aspire dashboard | Application Insights | The same traces, kept and searchable |
| RabbitMQ in a container | Service Bus topics and subscriptions | The relay and the consumer change their client library, and nothing else |

**What to do before any of that.** Add the things this demo leaves out: logins, versioned database migrations, the
saga recovery job, and a staged rollout with an automatic check ([chapter 30](../30-keeping-a-bad-deploy-to-one-corner/)).
And put a spending limit on the subscription first.

## Where this stops short of a real system

- One Postgres server holds all the databases. The point of separate databases is separate servers.
- Only payment events use the broker. Checkout still calls stock and payments directly, because it needs their
  answer before it can reply to the customer.
- The saga writes its log, and nothing reads it yet. A recovery job is the first hard exercise below.
- The card provider is a function that declines one card number.
- The services have `/admin` routes that reset tables and switch payments off. They exist for the demo.
- There are no logins, and the passwords only work on your machine.

## Try it

1. **Build 1.** Split the stock update into a `SELECT` followed by an `UPDATE`. Open a second connection and have
   two checkouts for the last linen throw read the count before either writes. What does the `CHECK (qty >= 0)`
   constraint do for you, and what does it not do?
2. **Build 2.** In the ordering module, import a file from inside `stock/` that isn't `api.py` (Python), or use one
   of Shop.Stock's internal classes (C#). Read the failure each one gives.
3. **Build 2.** Add a `reviews` slice to the catalogue module, with a table, and a line on the order page that shows
   the review count. Which files did you touch?
4. **Build 3.** Make the stock service return an error on `/release`. An order is now cancelled with its stock still
   held. Write the recovery job: read `checkout_sagas`, find orders whose last line isn't "finished", and release
   their stock.
5. **Build 3.** Remove the `ON CONFLICT` from the payments insert and run the payments tests. Then remove the version
   check from the read model's upsert and run the storefront tests.
6. **Build 3.** Stop the stock container while the others run (`docker compose stop stock`) and run the day. What
   does each line print, and is every one of them the behaviour you'd want?
