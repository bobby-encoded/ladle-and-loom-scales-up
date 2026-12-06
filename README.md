# Ladle & Loom Scales Up

Runnable code for the blog series **Ladle & Loom Scales Up**: a small shop grows from one server into a distributed
system, one incident at a time. Each chapter folder holds the idea, the story, and code in **Python and C#** that
prints the same output in both languages.

> Ladle & Loom is a fictional shop. The incidents are stories, told that way because a story is easier to remember
> than a list of patterns. The patterns, the numbers and the code are real.

## Chapters

| Chapter | What goes wrong | What the shop learns | Lab |
|---|---|---|---|
| [01 · Do we even have a scale problem?](01-do-we-have-a-scale-problem/) | A cooking creator features Ladle & Loom's pour-over set and traffic jumps fifteen times over. The one server is struggling, and the first instinct is a bigger machine or Kubernetes. Ten minutes with a pencil shows that most of the load is product photos. | Measure before you scale. Size for the peak, not the average. |  |
| [02 · What the database is doing on disk](02-what-the-database-does-on-disk/) | Ladle & Loom starts recording every view, click and cart change in a new table with several indexes. Checkout gets slow on a Thursday evening, and nothing about checkout had changed. | Match the storage engine to the write pattern. Every index is a tax on every write. |  |
| [03 · One database, many copies](03-one-database-many-copies/) | Ladle & Loom's only database server dies on a Wednesday afternoon. The last backup is from the night before, and the day's orders are on the machine that just stopped. | A backup brings data back. A replica keeps you running. Decide how much you can lose and how long you can be down, then pick. |  |
| [04 · "My review disappeared"](04-my-review-disappeared/) | maya posts a review of her pour-over set, reloads the page, and the review is gone. She posts it again. A few seconds later both appear. | Replicas are a little behind. Whoever just wrote something reads it from a copy that has it. | Postgres |
| [05 · Splitting the database](05-splitting-the-database/) | Ladle & Loom Market opens to 3,000 makers whose stock tools sync every minute. Writes swamp the database on launch morning, and one linen mill turns out to be 30% of all of them. | Replicas spread reads; shards spread writes. Pick the shard key by your queries, then check your biggest key. |  |
| [06 · Adding a server without moving everything](06-adding-a-server-without-moving-everything/) | Ladle & Loom adds a fourth cache server on a Thursday evening. Three quarters of the cache goes cold in a moment, every miss lands on the database, and rolling back makes it happen again. | Mod N moves almost everything; a ring moves only the new server's share. And a rollback is just another move. |  |
| [07 · Two "correct" updates, one lost](07-two-correct-updates-one-lost/) | At Ladle & Loom the owner adds 30 linen throws from a delivery while support writes off 12 damaged ones. The table should say 58. It says 70, and two days later four orders are taken for throws that aren't on the shelf. | Read, change, write is three steps. Make it one statement, lock it, or check it. A transaction alone does none of those. | Postgres |
| [08 · How many copies must agree?](08-how-many-copies-must-agree/) | Ladle & Loom keeps prices on three copies, two in North America and one in Europe. A price change waits for one copy and a read asks one copy. On a Sunday morning European shoppers see yesterday's price for the linen duvet cover, and six of them pay the new one. | Count the copies. If R + W > N, every read meets the latest write. Choose R and W per request, by what a stale answer costs. |  |
| [09 · Which write came last?](09-which-write-came-last/) | leo moves house and updates his address at Ladle & Loom. One app server's clock is 3 minutes 40 seconds fast, an older save carries a later timestamp, and his parcel goes to the old address with no error anywhere. | Clocks tell the time, not the order. Order writes by what they had seen; when neither saw the other, keep both. |  |
| [10 · Electing a leader](10-electing-a-leader/) | Ladle & Loom's standby database has a watchdog that promotes it when the primary stops answering. On a Thursday evening the network between them drops for a few minutes. Both servers take orders, and each ends up with orders the other has never seen. | A server can't tell "dead" from "can't reach". Let a majority of an odd number of voters pick the leader, and let the minority stop. |  |
| [11 · The leader that didn't know it was fired](11-the-leader-that-didnt-know-it-was-fired/) | Ladle & Loom runs two copies of its stock-sync worker with a lock between them. One is paused for forty seconds by the hosting provider, wakes up, and writes a stock count of 14 over the correct count of 3. Six linen throws are sold that don't exist. | A lock is a promise about time, and a paused process can't see time pass. Give every lock grant a bigger number, and let the storage refuse the smaller ones. |  |
| [12 · Where do we cut?](12-where-do-we-cut/) | A change to the stock table breaks the cart, because ten pieces of code read that table | Boundaries first: a modular monolith along bounded contexts, then extract only the modules that need it |  |
| [13 · Splitting the database without stopping the shop](13-splitting-the-database-without-stopping-the-shop/) | Stock moves to a new service in one overnight cutover; the new code has a bug and there is no way back | Move in reversible steps: parallel run from a change log, compare, flip, drop the old table last |  |
| [14 · One page, three services](14-one-page-three-services/) | The weekly sales report, once one query, becomes 2,806 network calls and slows checkout | Compose single lookups; keep read models fed by versioned state events for everything else |  |
| [15 · One order, three services](15-one-order-three-services/) | Ladle & Loom's checkout charges the card and then asks the stock service to reserve. When the stoneware mugs sell out, 33 customers are charged for mugs they won't get, and one more is charged by a server that restarted in the middle. | Hold before you charge. Write every step down. Give every step an undo, and let the log, not the request, finish the job. |  |
| [16 · Charged twice for one linen throw](16-charged-twice-for-one-linen-throw/) | leo buys a linen throw at Ladle & Loom. The card provider takes 34 seconds to answer, the broker gives the message to a second worker after 30, and leo is charged $119.00 twice. | Every message arrives twice, eventually. Name the action, claim the name once, and pass the name along. |  |
| [17 · "Shipped" before "paid"](17-shipped-before-paid/) | The payments service at Ladle & Loom starts keying its events by payment ID. One order's events now land on different partitions, and leo gets the email saying his throw has shipped before the one saying his payment was received. | Order lives inside a partition. Everything that must stay in order shares a key, and the key goes in the contract. |  |
| [18 · Saved the order, lost the event](18-saved-the-order-lost-the-event/) | Ladle & Loom's checkout saves the order and then publishes "order placed". A restart between the two leaves nine paid orders that no other service ever hears about: no confirmation email, no parcel. | Two systems, two writes, no transaction. Save the event with the data, then copy it out. |  |
| [19 · The queue that kept growing](19-the-queue-that-kept-growing/) | Ladle & Loom sends a newsletter to 210,000 subscribers through the same queue as its order emails. Order confirmations arrive three hours late, and customers who think their order failed place it again. | A queue hides overload as waiting. Alert on the age of the oldest message, give urgent work its own lane, and scale consumers to the bottleneck, not past it. |  |
| [20 · One bad message](20-one-bad-message/) | An app release at Ladle & Loom lets leo save his email as `leo@example,com`. The email worker retries his confirmation for ever, in order, and every order email behind it waits. | Retry what might work; park what can't, with the reason. Alert when anything is parked. Check data at the door, so less of it needs parking. |  |
| [21 · Retrying made it worse](21-retrying-made-it-worse/) | Ladle & Loom's card provider freezes for ten seconds on a Thursday evening. The storefront and the payments service both retry at once, the flood keeps the provider down, and checkout is out for twenty minutes. | Every retry is more load at the worst moment. Retry in one place, back off with jitter, and budget the total. |  |
| [22 · One slow service took down the shop](22-one-slow-service-took-down-the-shop/) | The recommendations service at Ladle & Loom slows to five seconds a call. Product pages and checkout share one pool of workers, every worker ends up waiting on a box of suggestions, and nobody can pay. | Slow is worse than down. Time out every call, give checkout its own workers, and break the circuit to anything you can live without. |  |
| [23 · Dropping the widget to save the checkout](23-dropping-the-widget-to-save-the-checkout/) | A preview email sends Ladle & Loom's storefront 130% of what its CPUs can do. The queue accepts everything, so every request is late, and maya waits nine seconds at checkout while the servers render a recommendations widget. | Past capacity, something gets dropped. Choose it: shed the least important work first, early and cheaply, and never work for someone who has already left. |  |
| [24 · The slowest of a hundred](24-the-slowest-of-a-hundred/) | Ladle & Loom's product page makes 40 calls in parallel. Every service's dashboard says it's fast, and one visitor in three still gets a slow page. | A page is as slow as its slowest call. Measure the page's percentiles; hedge the reads; fan out to fewer things. |  |
| [25 · The cache key that expired at midnight](25-the-cache-key-that-expired-at-midnight/) | The Winter Market sale opens at midnight at Ladle & Loom. The sale banner's cache entry expires at the same moment, five thousand requests run the same slow query, and checkout is broken for eleven minutes. | One miss rebuilds; everyone else waits or gets the old value. Never let a hot key expire on your peak. |  |
| [26 · The bot that bought every throw](26-the-bot-that-bought-every-throw/) | Two hundred linen throws go on sale at Ladle & Loom. A script running twenty accounts sends 400 checkout requests a second and takes 198 of them before a person has finished typing a card number. | Rate limits protect the server; purchase limits protect the stock. Key each one on something that's expensive to fake. |  |
| [27 · What does "working" mean?](27-what-does-working-mean/) | On sale day at Ladle & Loom every health check is green and the site-wide error rate is 0.02%. One checkout in twenty fails for ninety minutes, because one of twenty payments instances has a dead key, and no alert fires. | Measure what the customer feels. Page on how fast you're burning the budget, not on every error. |  |
| [28 · Is that server dead or just slow?](28-is-that-server-dead-or-just-slow/) | One server pauses, health checks remove all five, and nothing had crashed | Suspect, don't decide: adaptive timeouts, health checks on local state only, and a floor so checks never empty the pool |  |
| [29 · Two regions, both taking orders](29-two-regions-both-taking-orders/) | Both regions take orders against one stock count, oversell a limited item and reuse order numbers | One owner per record: a home region per customer, region-prefixed IDs, a share of stock per region with background moves |  |
| [30 · Keeping a bad deploy to one corner](30-keeping-a-bad-deploy-to-one-corner/) | One wrong setting, or one customer's bad upload, reaches every server and every customer at once | Bound the blast radius: staged rollouts with an automatic check, flags to separate deploy from release, and cells |  |
| [31 · Changing the engine while flying](31-changing-the-engine-while-flying/) | One renamed field in an event breaks three consumers, one of them silently | Expand, migrate, contract, with schemas and consumer contracts checked for compatibility in the build |  |

## The capstone

After the chapters, [capstone/](capstone/) builds the same shop three ways against a real Postgres database: a simple
app, a modular monolith, and three services over HTTP. All three run the same scripted day and give the same result,
so you can see what each step up costs and what it buys. Start there if you want to see the whole thing running, or
finish there once the chapters make sense.

## Setting up your laptop

Everything runs on your own machine. **No cloud account, no API keys and no AI models are needed** for this repo.

**1. Python 3.15 or newer, and uv**

- macOS and Linux: install uv with `curl -LsSf https://astral.sh/uv/install.sh | sh`, then `uv python install 3.15`.
- Windows (PowerShell): `powershell -ExecutionPolicy ByPass -c "irm https://astral.sh/uv/install.ps1 | iex"`, then
  `uv python install 3.15`.
- Details: https://docs.astral.sh/uv/getting-started/installation/

The chapter scripts use only the standard library, so `python3 <file>.py` is enough. The labs use `uv run`, which
installs each script's few packages (listed at the top of the file) into a cache, not into your system Python.

**2. The .NET 11 SDK**

Download it from https://dotnet.microsoft.com/download (pick .NET 11, the SDK). The C# files are file-based apps:
`dotnet run File.cs` builds and runs one file, no project needed. The first run of each file takes a few seconds
longer while it builds.

**3. Docker, for the labs only**

Chapters 4 and 7 have labs that run a real Postgres, and so does the capstone. Install Docker Desktop (https://www.docker.com/products/docker-desktop/)
on macOS or Windows, or Docker Engine on Linux, and start it. The labs use local passwords that only work on your
machine. You can skip Docker if you only want the chapter scripts.

**4. Check it works**

```bash
cd 01-do-we-have-a-scale-problem
python3 envelope.py
dotnet run Envelope.cs
```

Both should print the same table.

## Running it

- **A chapter:** `cd` into its folder, then `python3 <file>.py` and `dotnet run <File>.cs`. Both print the same output.
- **The chapter 4 lab:** from this folder, `docker compose up -d` starts a Postgres leader on port 55433 and a replica
  on 55434 that applies changes 4 seconds late on purpose. Then follow `04-my-review-disappeared/README.md`.
  `docker compose down -v` removes everything.
- **The chapter 7 lab:** has its own compose file; see `07-two-correct-updates-one-lost/README.md`.
- **Ports in use?** Stop whatever uses 55433, 55434 or 55607, or change the left-hand port numbers in the compose file.

## Read the series

https://www.bobbyencoded.com/series/ladle-and-loom-scales-up
