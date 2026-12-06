# 29 · Two regions, both taking orders

## The idea

Two regions can both take orders only if no two of them decide the same thing. When each region writes and copies its
changes to the other in the background, each decides on a view of the other that is a moment old. Any rule about a
total (stock that mustn't go below zero, a number that must be unique) then breaks. The fix is to give every record and
every unit of stock one owner: a home region for each customer's data, a region in every order number, and a share of
the stock that each region sells by itself.

## The story

Ladle & Loom's checkout ran only in North America, so when that region was unreachable for 47 minutes, Europe couldn't
sell anything. The shop then let both regions take orders against one stock count. At the next restock it sold 202
linen throws from a batch of 200, and two customers on different continents were given the same order number.

## What it builds

One restock, four ways: 200 throws, 600 people trying to buy one, and North America unreachable for part of it.

| Run | Who decides |
|---|---|
| 1 | Both regions, against one shared count, each numbering its own orders |
| 2 | Only North America; Europe sends its checkouts there |
| 3 | Each region owns a share (120 and 80) and sells only that |
| 4 | The same, with stock moved to the region running low |

## Run it

```bash
python3 regions.py
dotnet run Regions.cs
```

Both print the same output.

## What it prints

```
1. both regions take orders against one shared count, each with its own order numbers
  throws sold                                          202   (2 more than exist)
  order numbers used twice                              83
  checkouts refused while North America was down         0
  European checkouts that crossed the ocean              0   (+180 ms each)
  told sold out while the other region had stock         0

2. only North America takes orders; Europe sends its checkouts there
  throws sold                                          200   (0 more than exist)
  order numbers used twice                               0
  checkouts refused while North America was down        60
  European checkouts that crossed the ocean             81   (+180 ms each)
  told sold out while the other region had stock         0

4. each region owns a share, and stock is moved to the region running low
  throws sold                                          200   (0 more than exist)
  order numbers used twice                               0
  checkouts refused while North America was down         0
  European checkouts that crossed the ocean              0   (+180 ms each)
  told sold out while the other region had stock        26
```

(Trimmed. Run 3, a fixed split with no moves, turns away 61 people while the other region has stock.)

Run 1 oversells by 2, which is small enough to pass every test. Run 2 is correct and stops selling when North America is
away. Runs 3 and 4 never oversell and never wait on the other region. Their cost is the last line: people told "sold
out" while throws sit in the other region's share.

## How it works

- **The buyers:** 600 attempts from a fixed seed, 4 in 10 nearest to Europe.
- **The outage:** North America is unreachable for attempts 100 to 159. Its customers are sent to Europe in runs 1, 3
  and 4. In run 2 nobody can check out.
- **The shared count (run 1):** each region subtracts its own sales and what it has heard of the other's, which is 5
  attempts old.
- **The move (run 4):** every 20 attempts, if a region has fewer than 10 left, half the difference is moved to it. The
  giving region's count goes down before the other's goes up.

## Try it

Set `REPLICATION_LAG` to 50 and look at run 1. Then set `EU_ALLOCATION` to 20 and compare runs 3 and 4.
